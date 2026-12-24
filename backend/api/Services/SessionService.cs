using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Sso.Api.Data;
using Sso.Api.Models;

namespace Sso.Api.Services;

public sealed record SessionIdentity(string Email, string TokenHash, string? DisplayName, bool IsAdmin);

public sealed class SessionService(AppDbContext db, IConfiguration configuration)
{
    public const string CookieName = "sso_session";

    private static long _lastCleanupTicks;
    private int SessionHours => int.TryParse(configuration["Sso:SessionHours"], out var hours) ? hours : 8;

    public static string HashToken(string token)
        => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    /// <summary>过期/已撤销会话定期清理，避免每次登录都做全表 DELETE。</summary>
    private static bool ShouldCleanup()
    {
        var now = DateTime.UtcNow.Ticks;
        var last = Interlocked.Read(ref _lastCleanupTicks);
        return now - last > TimeSpan.FromMinutes(5).Ticks
            && Interlocked.CompareExchange(ref _lastCleanupTicks, now, last) == last;
    }

    public async Task<string> CreateAsync(string email, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        if (ShouldCleanup())
            await CleanupExpiredAsync(now, cancellationToken);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            var entity = new SsoSession
            {
                TokenHash = HashToken(token),
                Email = email,
                CreatedAtUtc = now,
                ExpiresAtUtc = now.AddHours(SessionHours)
            };
            db.Sessions.Add(entity);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return token;
            }
            catch (DbUpdateException) when (attempt == 0)
            {
                // 256 位随机值几乎不会碰撞；依赖主键唯一约束兜底，冲突时清理过期记录后重试一次。
                db.Entry(entity).State = EntityState.Detached;
                await CleanupExpiredAsync(now, cancellationToken);
            }
        }
        throw new InvalidOperationException("无法生成唯一会话令牌。");
    }

    /// <summary>SSO-21: 过期/已撤销会话清理，创建与冲突重试共用。</summary>
    private Task CleanupExpiredAsync(DateTime now, CancellationToken cancellationToken)
        => db.Sessions
            .Where(x => x.ExpiresAtUtc < now || x.RevokedAtUtc != null)
            .ExecuteDeleteAsync(cancellationToken);

    /// <summary>一次 SQL 往返读取有效会话与用户信息，避免控制器先查 Sessions 再查 Users。</summary>
    public async Task<SessionIdentity?> FindActiveWithUserAsync(string token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(token))
            return null;

        var hash = HashToken(token);
        var now = DateTime.UtcNow;
        return await (
            from s in db.Sessions.AsNoTracking()
            join u in db.Users.AsNoTracking() on s.Email equals u.Email into users
            from u in users.DefaultIfEmpty()
            where s.TokenHash == hash && s.RevokedAtUtc == null && s.ExpiresAtUtc > now
            select new SessionIdentity(s.Email, s.TokenHash, u != null ? u.DisplayName : null, u != null && u.IsAdmin)
        ).FirstOrDefaultAsync(cancellationToken);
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
