using System.Security.Cryptography;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Sso.Api.Data;
using Sso.Api.Models;

namespace Sso.Api.Services;

public sealed class SessionService(AppDbContext db, IConfiguration configuration)
{
    public const string CookieName = "sso_session";

    private int SessionHours => int.TryParse(configuration["Sso:SessionHours"], out var hours) ? hours : 8;

    public static string HashToken(string token)
        => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    public async Task<string> CreateAsync(string email, CancellationToken cancellationToken)
    {
        // 清理过期会话，避免表无限增长。
        var now = DateTime.UtcNow;
        await db.Sessions
            .Where(x => x.ExpiresAtUtc < now || x.RevokedAtUtc != null)
            .ExecuteDeleteAsync(cancellationToken);

        string token;
        string hash;
        do
        {
            token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            hash = HashToken(token);
        }
        while (await db.Sessions.AnyAsync(x => x.TokenHash == hash, cancellationToken));

        db.Sessions.Add(new SsoSession
        {
            TokenHash = hash,
            Email = email,
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddHours(SessionHours)
        });
        await db.SaveChangesAsync(cancellationToken);
        return token;
    }

    public async Task<SsoSession?> ValidateAsync(string token, CancellationToken cancellationToken)
    {
        var hash = HashToken(token);
        return await db.Sessions.AsNoTracking().SingleOrDefaultAsync(
            x => x.TokenHash == hash && x.RevokedAtUtc == null && x.ExpiresAtUtc > DateTime.UtcNow,
            cancellationToken);
    }

    /// <summary>给业务系统后端校验会话是否仍有效；全局登出后这里立即返回 false。</summary>
    public async Task<bool> IsActiveByHashAsync(string hash, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(hash))
            return false;
        return await db.Sessions.AsNoTracking().AnyAsync(
            x => x.TokenHash == hash && x.RevokedAtUtc == null && x.ExpiresAtUtc > DateTime.UtcNow,
            cancellationToken);
    }

    public async Task RevokeAsync(string token, CancellationToken cancellationToken)
    {
        var hash = HashToken(token);
        var session = await db.Sessions.SingleOrDefaultAsync(x => x.TokenHash == hash, cancellationToken);
        if (session is not null && session.RevokedAtUtc is null)
        {
            session.RevokedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
