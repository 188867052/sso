using SharedKit.Security;

namespace Sso.Api.Models;

public interface ISsoPasswordHasher
{
    string HashPassword(string password);
    bool VerifyHashedPassword(string hashedPassword, string providedPassword);
}

/// <summary>
/// PBKDF2-HMAC-SHA256（v1.salt.hash）密码哈希，实现统一收敛到共享组件库
/// <see cref="SharedKit.Security.PasswordHasher"/>（SSO-34 / SHAREDKIT-4），保持既有账号格式兼容。
/// </summary>
public sealed class SsoPasswordHasher : ISsoPasswordHasher
{
    public string HashPassword(string password) => PasswordHasher.Hash(password);

    public bool VerifyHashedPassword(string hashedPassword, string providedPassword)
        => PasswordHasher.Verify(hashedPassword, providedPassword);
}
