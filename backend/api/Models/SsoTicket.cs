namespace Sso.Api.Models;

/// <summary>一次性登录票据：SSO 签发，业务系统后端服务器到服务器校验后消费。</summary>
public sealed class SsoTicket
{
    public required string Ticket { get; set; }
    public required string ClientId { get; set; }
    public required string Email { get; set; }
    public required string DisplayName { get; set; }
    public required string RedirectUri { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? ConsumedAtUtc { get; set; }
}
