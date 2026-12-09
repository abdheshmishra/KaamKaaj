using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Bookings.Contracts;

namespace WorkerMarketplace.API.Bookings;

/// <summary>
/// Jobs as the people who do them see them: requests to answer, today's and upcoming jobs, past jobs.
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/provider/jobs")]
[Produces("application/json")]
[Authorize(Policy = AccessPolicies.ProviderWorker)]
public sealed class ProviderJobsController(ProviderJobQueries jobs) : ControllerBase
{
    /// <summary>view = inbox (default; individual workers only), today, upcoming or past.</summary>
    [HttpGet]
    public async Task<ActionResult<JobList>> List([FromQuery] string? view, [FromQuery] string? cursor,
        [FromQuery] int? limit, CancellationToken ct) =>
        Ok(await jobs.ListMyJobsAsync(view, cursor, limit, RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));

    [HttpGet("{bookingId:guid}")]
    public async Task<ActionResult<ProviderJobDetail>> Get(Guid bookingId, CancellationToken ct) =>
        Ok(await jobs.GetJobAsync(bookingId, RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));
}
