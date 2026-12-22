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
    TicketService tickets,
    IConfiguration configuration) : ControllerBase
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
        if (hasTarget && !await clients.IsAllowedAsync(request.ClientId!, request.RedirectUri!, cancellationToken))
            return BadRequest(new { message = "接入系统或回跳地址未授权。" });

        var token = await sessions.CreateAsync(user.Email, cancellationToken);
        AppendCookie(token);

        // 有目标：签发票据回跳业务系统；无目标：进入 SSO 管理页，由用户自己选系统。
        if (hasTarget)
        {
            var ticket = await tickets.IssueAsync(
                request.ClientId!, user.Email, user.DisplayName, request.RedirectUri!,
                SessionService.HashToken(token), cancellationToken);
            var redirectUrl = BuildRedirect(request.RedirectUri!, ticket, request.State, request.Next);
            return Ok(new LoginResult(redirectUrl, user.Email, user.DisplayName, user.IsAdmin));
        }

        return Ok(new LoginResult("/", user.Email, user.DisplayName, user.IsAdmin));
    }

    [HttpGet("session")]
    public async Task<ActionResult<SessionResult>> Session(CancellationToken cancellationToken)
    {
        var token = Request.Cookies[SessionService.CookieName];
        if (string.IsNullOrEmpty(token))
            return Ok(new SessionResult(false, null, null, null));

        var session = await sessions.ValidateAsync(token, cancellationToken);
        if (session is null)
            return Ok(new SessionResult(false, null, null, null));

        var user = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Email == session.Email, cancellationToken);
        return Ok(new SessionResult(true, session.Email, user?.DisplayName, user?.IsAdmin ?? false));
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var token = Request.Cookies[SessionService.CookieName];
        if (!string.IsNullOrEmpty(token))
            await sessions.RevokeAsync(token, cancellationToken);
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
        if (!await clients.IsAllowedAsync(clientId, redirectUri, cancellationToken))
            return BadRequest(new { message = "接入系统或回跳地址未授权。" });

        var token = Request.Cookies[SessionService.CookieName];
        var session = string.IsNullOrEmpty(token) ? null : await sessions.ValidateAsync(token, cancellationToken);
        if (session is null)
            return Ok(new { needLogin = true, clientId, redirectUri, state, next });

        // 已登录但用户尚未确认：不要自动换票回跳，让用户明确选择用当前账号登录。
        if (!confirm)
        {
            var displayName = await db.Users.AsNoTracking()
                .Where(user => user.Email == session.Email)
                .Select(user => user.DisplayName)
                .FirstOrDefaultAsync(cancellationToken) ?? session.Email;
            return Ok(new { needLogin = false, needConfirm = true, email = session.Email, displayName });
        }

        var ticket = await tickets.IssueAsync(
            clientId, session.Email, session.Email, redirectUri, session.TokenHash, cancellationToken);
        return Ok(new LoginResult(BuildRedirect(redirectUri, ticket, state, next), session.Email, session.Email, false));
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
