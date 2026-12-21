namespace Sso.Api.Models;

/// <summary>SSO 登录会话。Cookie 仅存放随机 token，库里存放其哈希。</summary>
public sealed class SsoSession
{
    public required string TokenHash { get; set; }
    public required string Email { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
}
