using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Sso.Api.Services;

namespace Sso.Api.Controllers;

/// <summary>
/// 业务系统后端服务器到服务器校验 SSO 会话：签发的 JWT 携带会话哈希，
/// 会话一旦撤销，所有接入系统的 token 立即失效，实现真正的单点登出。
/// </summary>
[ApiController]
[Route("api/sso/sessions")]
public sealed class SessionsController(SessionService sessions, IConfiguration configuration) : ControllerBase
{
    [HttpPost("check")]
    [EnableRateLimiting("sso-validate")]
    public async Task<ActionResult<SessionCheckResult>> Check(
        SessionCheckRequest request, CancellationToken cancellationToken)
    {
        var expectedSecret = configuration[$"Sso:Clients:{request.ClientId}:Secret"];
        if (string.IsNullOrEmpty(expectedSecret)
            || !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(expectedSecret),
                Encoding.UTF8.GetBytes(request.ClientSecret ?? string.Empty)))
            return Unauthorized(new { message = "客户端密钥无效。" });

        var active = await sessions.IsActiveByHashAsync(request.SessionHash ?? string.Empty, cancellationToken);
        return Ok(new SessionCheckResult(active));
    }
}

public sealed record SessionCheckRequest(
    [Required, MaxLength(64)] string ClientId,
    [MaxLength(256)] string? ClientSecret,
    [MaxLength(128)] string? SessionHash);

public sealed record SessionCheckResult(bool Active);
