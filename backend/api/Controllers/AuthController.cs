using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Sso.Api.Data;
using Sso.Api.Models;
using Sso.Api.Services;

namespace Sso.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    AppDbContext db,
    ISsoPasswordHasher hasher,
    SessionService sessions,
    ClientRegistry clients,
    TicketService tickets) : ControllerBase
{
    [HttpPost("login")]
    [EnableRateLimiting("sso-login")]
    public async Task<ActionResult<LoginResult>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Email == email, cancellationToken);
        if (user is null || !hasher.VerifyHashedPassword(user.PasswordHash, request.Password))
            return Unauthorized(new { message = "邮箱或密码不正确。" });

        var hasTarget = !string.IsNullOrWhiteSpace(request.ClientId)
            && !string.IsNullOrWhiteSpace(request.RedirectUri);

        // 业务系统发起的登录要先校验目标；直接登录 SSO 则不需要目标。
        if (hasTarget)
        {
            var invalidTarget = await ValidateTargetAsync(request.ClientId!, request.RedirectUri!, cancellationToken);
            if (invalidTarget is not null) return invalidTarget;
        }

        var token = await sessions.CreateAsync(user.Email, cancellationToken);
        AppendCookie(token);

        // 有目标：签发票据回跳业务系统；无目标：进入 SSO 管理页，由用户自己选系统。
        if (hasTarget)
        {
            return Ok(await IssueRedirectAsync(
                request.ClientId!, user.Email, user.DisplayName, user.IsAdmin,
                request.RedirectUri!, SessionService.HashToken(token),
                request.State, request.Next, cancellationToken));
        }

        return Ok(new LoginResult("/", user.Email, user.DisplayName, user.IsAdmin));
    }

    [HttpGet("session")]
    public async Task<ActionResult<SessionResult>> Session(CancellationToken cancellationToken)
    {
        var identity = await sessions.FindActiveWithUserAsync(SessionCookieToken, cancellationToken);
        return Ok(identity is null
            ? new SessionResult(false, null, null, null)
            : new SessionResult(true, identity.Email, identity.DisplayName, identity.IsAdmin));
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(SessionCookieToken))
            await sessions.RevokeAsync(SessionCookieToken, cancellationToken);
        Response.Cookies.Delete(SessionService.CookieName, new CookieOptions { Path = "/" });
        return Ok(new { ok = true });
    }

    /// <summary>
    /// 已登录用户免密换票：业务系统把浏览器带到这里，SSO 若已有会话就直接签发票据回跳；
    /// 否则返回 needLogin，由前端展示登录页。
    /// </summary>
    [HttpGet("authorize")]
    public async Task<IActionResult> Authorize(
        [FromQuery] string clientId,
        [FromQuery] string redirectUri,
        [FromQuery] string? state,
        [FromQuery] string? next,
        [FromQuery] bool confirm,
        CancellationToken cancellationToken)
    {
        var invalidTarget = await ValidateTargetAsync(clientId, redirectUri, cancellationToken);
        if (invalidTarget is not null) return invalidTarget;

        var identity = await sessions.FindActiveWithUserAsync(SessionCookieToken, cancellationToken);
        if (identity is null)
            return Ok(new { needLogin = true, clientId, redirectUri, state, next });

        var displayName = identity.DisplayName ?? identity.Email;

        // 已登录但用户尚未确认：不要自动换票回跳，让用户明确选择用当前账号登录。
        if (!confirm)
            return Ok(new { needLogin = false, needConfirm = true, email = identity.Email, displayName });

        return Ok(await IssueRedirectAsync(
            clientId, identity.Email, displayName, identity.IsAdmin,
            redirectUri, identity.TokenHash, state, next, cancellationToken));
    }

    /// <summary>SSO-21: 登录与免密授权共用的接入系统/回跳地址校验。</summary>
    private async Task<ActionResult?> ValidateTargetAsync(
        string clientId, string redirectUri, CancellationToken cancellationToken)
        => await clients.IsAllowedAsync(clientId, redirectUri, cancellationToken)
            ? null
            : BadRequest(new { message = "接入系统或回跳地址未授权。" });

    private string SessionCookieToken => Request.Cookies[SessionService.CookieName] ?? string.Empty;

    /// <summary>签发一次性票据并构造业务系统回跳地址，登录与免密授权共用。</summary>
    private async Task<LoginResult> IssueRedirectAsync(
        string clientId, string email, string displayName, bool isAdmin,
        string redirectUri, string? sessionHash, string? state, string? next,
        CancellationToken cancellationToken)
    {
        var ticket = await tickets.IssueAsync(
            clientId, email, displayName, redirectUri, sessionHash, cancellationToken);
        return new LoginResult(BuildRedirect(redirectUri, ticket, state, next), email, displayName, isAdmin);
    }

    private void AppendCookie(string token)
    {
        Response.Cookies.Append(SessionService.CookieName, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            MaxAge = TimeSpan.FromHours(8)
        });
    }

    private static string BuildRedirect(string redirectUri, string ticket, string? state, string? next)
    {
        var separator = redirectUri.Contains('?') ? '&' : '?';
        var query = new List<string> { $"ticket={Uri.EscapeDataString(ticket)}" };
        if (!string.IsNullOrEmpty(state))
            query.Add($"state={Uri.EscapeDataString(state)}");
        if (!string.IsNullOrEmpty(next))
            query.Add($"next={Uri.EscapeDataString(next)}");
        return $"{redirectUri}{separator}{string.Join('&', query)}";
    }
}

public sealed record LoginRequest(
    [Required, EmailAddress, MaxLength(320)] string Email,
    [Required, MinLength(1), MaxLength(128)] string Password,
    [MaxLength(64)] string? ClientId,
    [MaxLength(2000)] string? RedirectUri,
    [MaxLength(256)] string? State,
    [MaxLength(1000)] string? Next);

public sealed record LoginResult(string RedirectUrl, string Email, string DisplayName, bool IsAdmin = false);

public sealed record SessionResult(bool Authenticated, string? Email, string? DisplayName, bool? IsAdmin);
