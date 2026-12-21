namespace Sso.Api.Models;

/// <summary>SSO 中央账号。两个业务系统只保存本地影子账号，不保存密码。</summary>
public sealed class SsoUser
{
    public int Id { get; set; }
    public required string Email { get; set; }
    public required string DisplayName { get; set; }
    public required string PasswordHash { get; set; }
    public bool IsAdmin { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
