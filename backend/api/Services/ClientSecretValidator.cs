using System.Security.Cryptography;
using System.Text;

namespace Sso.Api.Services;

/// <summary>统一校验接入系统的客户端密钥（常量时间比对），供票据与会话校验端点复用。</summary>
public sealed class ClientSecretValidator(IConfiguration configuration)
{
    public bool IsValid(string? clientId, string? clientSecret)
    {
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
            return false;

        var expected = configuration[$"Sso:Clients:{clientId}:Secret"];
        if (string.IsNullOrEmpty(expected))
            return false;

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(clientSecret));
    }
}
