using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.Application.Geography;
using WorkerMarketplace.Application.Geography.Contracts;

namespace WorkerMarketplace.API.Discovery;

/// <summary>The area picker used by every address and service-area screen. No sign-in needed.</summary>
[ApiController]
[ApiVersion(1)]
[AllowAnonymous]
[Route(ApiRoutes.Prefix + "/geo")]
[Produces("application/json")]
public sealed class GeoController(GeoAreasService areas) : ControllerBase
{
    /// <summary><c>?level=Ward&amp;parentId=120&amp;enabledOnly=true</c>; parentId is needed below Province.</summary>
    [HttpGet("areas")]
    public async Task<ActionResult<GeoAreaList>> Areas([FromQuery] string? level, [FromQuery] int? parentId,
        [FromQuery] bool? enabledOnly, CancellationToken ct)
    {
        if (!Enum.TryParse<GeoLevel>(level, ignoreCase: true, out var geoLevel) || !Enum.IsDefined(geoLevel))
        {
            throw QueryErrors.QueryInvalid("level", string.IsNullOrEmpty(level) ? "REQUIRED" : "INVALID_VALUE");
        }

        if (geoLevel != GeoLevel.Province && parentId is null)
        {
            throw QueryErrors.QueryInvalid("parentId", "REQUIRED");
        }

        var language = RequestLanguage.Of(HttpContext);
        return Ok(await areas.ListAsync(geoLevel, parentId, enabledOnly ?? true, language, ct).ConfigureAwait(false));
    }
}
