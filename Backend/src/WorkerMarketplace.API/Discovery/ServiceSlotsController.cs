using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Application.Discovery.Contracts;

namespace WorkerMarketplace.API.Discovery;

/// <summary>The start times customers can pick for a service. No sign-in needed.</summary>
[ApiController]
[ApiVersion(1)]
[AllowAnonymous]
[Route(ApiRoutes.Prefix + "/catalog/services")]
[Produces("application/json")]
public sealed class ServiceSlotsController(ServiceSlotsService slots) : ControllerBase
{
    /// <summary><c>?wardId=1203&amp;date=2026-12-02&amp;quantity=3</c> (quantity for per-unit and per-hour services).</summary>
    [HttpGet("{serviceId:guid}/slots")]
    [EnableRateLimiting(RateLimits.ProviderSearch)]
    public async Task<ActionResult<ServiceSlots>> Slots(Guid serviceId, [FromQuery] int? wardId,
        [FromQuery] string? date, [FromQuery] int? quantity, CancellationToken ct)
    {
        var ward = wardId ?? throw QueryErrors.QueryInvalid("wardId", "REQUIRED");
        var day = ProvidersController.ParseDate(date, "date");
        return Ok(await slots.SlotsAsync(serviceId, ward, day, quantity, ct).ConfigureAwait(false));
    }
}
