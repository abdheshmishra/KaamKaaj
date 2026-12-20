using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Bookings.Contracts;

namespace WorkerMarketplace.API.Bookings;

/// <summary>The company admin's job inbox: new requests, jobs waiting for a member, active and past jobs.</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/company/jobs")]
[Produces("application/json")]
[Authorize(Policy = AccessPolicies.CompanyAdmin)]
public sealed class CompanyJobsController(ProviderJobQueries jobs) : ControllerBase
{
    /// <summary>view = new (default), needs-action, active or past.</summary>
    [HttpGet]
    public async Task<ActionResult<JobList>> List([FromQuery] string? view, [FromQuery] string? cursor,
        [FromQuery] int? limit, CancellationToken ct) =>
        Ok(await jobs.ListCompanyJobsAsync(view, cursor, limit, RequestLanguage.Of(HttpContext), ct)
            .ConfigureAwait(false));

    /// <summary>
    /// One of the company's jobs. The same detail as GET /provider/jobs/{id}, for an admin who does not do jobs
    /// themselves (that endpoint needs a worker who can take jobs).
    /// </summary>
    [HttpGet("{bookingId:guid}")]
    public async Task<ActionResult<ProviderJobDetail>> Get(Guid bookingId, CancellationToken ct) =>
        Ok(await jobs.GetJobAsync(bookingId, RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));
}
