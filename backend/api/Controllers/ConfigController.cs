using Microsoft.AspNetCore.Mvc;
using Sso.Api.Data;
using Sso.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Sso.Api.Controllers;

/// <summary>公开配置：登录页用它显示可用系统，不做任何敏感信息下发。</summary>
[ApiController]
[Route("api/sso")]
public sealed class ConfigController(AppDbContext db, IConfiguration configuration) : ControllerBase
{
    /// <summary>管理页可选的目标系统清单（不含任何默认项）。</summary>
    [HttpGet("config")]
    public async Task<ActionResult<SsoConfigDto>> Config(CancellationToken cancellationToken)
    {
        // 禁止中间代理/浏览器缓存，避免重启瞬间或配置缺失时的空列表被缓存。
        Response.Headers.CacheControl = "no-store";
        var targets = configuration.GetSection("Sso:Targets").Get<SsoTargetDto[]>() ?? [];
        if (targets.Length == 0)
        {
            // 配置未注入时回退到 Clients 表，避免管理台出现「暂无可用的接入系统」。
            var clients = await db.Clients.AsNoTracking()
                .Where(x => x.Enabled)
                .OrderBy(x => x.DisplayName)
                .ToListAsync(cancellationToken);
            targets = clients.Select(BuildFallbackTarget)
                .Where(x => x is not null)
                .Select(x => x!)
                .ToArray();
        }
        return Ok(new SsoConfigDto(targets));
    }

    private static SsoTargetDto? BuildFallbackTarget(SsoClient client)
    {
        var prefixes = client.AllowedRedirectPrefixes
            .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var baseUrl = prefixes
            .Select(p => Uri.TryCreate(p, UriKind.Absolute, out var uri) ? uri : null)
            .Where(u => u is not null && (u.Scheme == "http" || u.Scheme == "https")
                && !string.Equals(u.Host, "localhost", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(u.Host, "127.0.0.1", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(u.Host, "::1", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(u => !u!.IsDefaultPort)
            .FirstOrDefault();
        if (baseUrl is null) return null;
        var root = $"{baseUrl.Scheme}://{baseUrl.Authority}";
        return new SsoTargetDto(
            client.ClientId,
            client.DisplayName,
            $"{root}/api/auth/sso/callback",
            $"{root}/");
    }

    [HttpGet("clients")]
    public async Task<ActionResult<IReadOnlyList<ClientInfo>>> Clients(CancellationToken cancellationToken)
    {
        var clients = await db.Clients.AsNoTracking()
            .Where(x => x.Enabled)
            .OrderBy(x => x.DisplayName)
            .Select(x => new ClientInfo(x.ClientId, x.DisplayName))
            .ToListAsync(cancellationToken);
        return Ok(clients);
    }
}

public sealed record ClientInfo(string ClientId, string DisplayName);

public sealed record SsoTargetDto(string ClientId, string DisplayName, string RedirectUri, string HomeUrl);

public sealed record SsoConfigDto(IReadOnlyList<SsoTargetDto> Targets);
