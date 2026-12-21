namespace Sso.Api.Models;

/// <summary>接入 SSO 的业务系统（jira / quant）。</summary>
public sealed class SsoClient
{
    public required string ClientId { get; set; }
    public required string DisplayName { get; set; }

    /// <summary>允许回跳的地址前缀，防止开放重定向。多个用分号分隔。</summary>
    public required string AllowedRedirectPrefixes { get; set; }

    public bool Enabled { get; set; } = true;
}
