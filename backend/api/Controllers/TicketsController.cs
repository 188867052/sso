using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Sso.Api.Services;

namespace Sso.Api.Controllers;

/// <summary>
/// 业务系统后端服务器到服务器校验票据：票据一次性消费 + 客户端密钥比对。
/// 浏览器永远拿不到 SharedSecret，只拿到一次性 ticket。
/// </summary>
[ApiController]
[Route("api/sso/tickets")]
public sealed class TicketsController(TicketService tickets, IConfiguration configuration) : ControllerBase
{
    [HttpPost("validate")]
    [EnableRateLimiting("sso-validate")]
    public async Task<ActionResult<TicketValidationResult>> Validate(
        ValidateTicketRequest request, CancellationToken cancellationToken)
    {
        var expectedSecret = configuration[$"Sso:Clients:{request.ClientId}:Secret"];
        if (string.IsNullOrEmpty(expectedSecret)
            || !CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(expectedSecret),
                System.Text.Encoding.UTF8.GetBytes(request.ClientSecret ?? string.Empty)))
            return Unauthorized(new { message = "客户端密钥无效。" });

        var ticket = await tickets.ConsumeAsync(request.Ticket, request.ClientId, request.RedirectUri, cancellationToken);
        if (ticket is null)
            return Unauthorized(new { message = "票据无效、已使用或已过期。" });

        return Ok(new TicketValidationResult(
            ticket.Email, ticket.DisplayName, TicketService.ParseSessionHash(request.Ticket)));
    }
}

public sealed record ValidateTicketRequest(
    [Required, MaxLength(128)] string Ticket,
    [Required, MaxLength(64)] string ClientId,
    [MaxLength(256)] string? ClientSecret,
    [Required, MaxLength(2000)] string RedirectUri);

public sealed record TicketValidationResult(string Email, string DisplayName, string? SessionHash);
