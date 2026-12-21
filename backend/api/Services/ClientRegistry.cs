using Microsoft.EntityFrameworkCore;
using Sso.Api.Data;

namespace Sso.Api.Services;

/// <summary>校验接入系统与其回跳地址，防止开放重定向。</summary>
public sealed class ClientRegistry(AppDbContext db)
{
    public async Task<bool> IsAllowedAsync(string clientId, string redirectUri, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(redirectUri))
            return false;
        if (!Uri.TryCreate(redirectUri, UriKind.Absolute, out var uri))
            return false;

        var client = await db.Clients.AsNoTracking()
            .SingleOrDefaultAsync(x => x.ClientId == clientId && x.Enabled, cancellationToken);
        if (client is null)
            return false;

        var prefix = uri.GetLeftPart(UriPartial.Authority);
        return client.AllowedRedirectPrefixes
            .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(allowed => prefix.Equals(allowed, StringComparison.OrdinalIgnoreCase)
                         || redirectUri.StartsWith(allowed, StringComparison.OrdinalIgnoreCase));
    }
}
