using Microsoft.AspNetCore.Mvc;
using Sso.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Sso.Api.Controllers;

/// <summary>公开配置：登录页用它显示可用系统，不做任何敏感信息下发。</summary>
[ApiController]
[Route("api/sso")]
public sealed class ConfigController(AppDbContext db, IConfiguration configuration) : ControllerBase
{
    /// <summary>管理页可选的目标系统清单（不含任何默认项）。</summary>
    [HttpGet("config")]
    public ActionResult<SsoConfigDto> Config()
    {
        var targets = configuration.GetSection("Sso:Targets").Get<SsoTargetDto[]>() ?? [];
        return Ok(new SsoConfigDto(targets));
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
