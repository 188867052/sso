using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Sso.Api.Data;
using Sso.Api.Models;

namespace Sso.Api.Services;

public sealed class TicketService(AppDbContext db, IConfiguration configuration)
{
    private int TtlSeconds => int.TryParse(configuration["Sso:TicketTtlSeconds"], out var ttl) ? ttl : 120;

    public async Task<string> IssueAsync(
        string clientId, string email, string displayName, string redirectUri, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        await db.Tickets.Where(x => x.ExpiresAtUtc < now).ExecuteDeleteAsync(cancellationToken);

        string ticket;
        do
        {
            ticket = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        }
        while (await db.Tickets.AnyAsync(x => x.Ticket == ticket, cancellationToken));

        db.Tickets.Add(new SsoTicket
        {
            Ticket = ticket,
            ClientId = clientId,
            Email = email,
            DisplayName = displayName,
            RedirectUri = redirectUri,
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddSeconds(TtlSeconds)
        });
        await db.SaveChangesAsync(cancellationToken);
        return ticket;
    }

    /// <summary>一次性消费：校验通过的票据立即标记已使用，重放直接拒绝。</summary>
    public async Task<SsoTicket?> ConsumeAsync(
        string ticket, string clientId, string redirectUri, CancellationToken cancellationToken)
    {
        var entity = await db.Tickets.SingleOrDefaultAsync(
            x => x.Ticket == ticket
              && x.ClientId == clientId
              && x.ConsumedAtUtc == null
              && x.ExpiresAtUtc > DateTime.UtcNow,
            cancellationToken);
        if (entity is null)
            return null;
        if (!string.Equals(entity.RedirectUri, redirectUri, StringComparison.Ordinal))
            return null;

        entity.ConsumedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return entity;
    }
}
