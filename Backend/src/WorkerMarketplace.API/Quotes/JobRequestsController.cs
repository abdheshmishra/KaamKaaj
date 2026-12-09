using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Quotes;
using WorkerMarketplace.Application.Quotes.Contracts;

namespace WorkerMarketplace.API.Quotes;

/// <summary>
/// The customer's side of asking for quotes: send a request, see and compare the answers, choose one (which makes a
/// booking request) or cancel.
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/job-requests")]
[Produces("application/json")]
[Authorize(Policy = AccessPolicies.Customer)]
public sealed class JobRequestsController(
    JobRequestService requests,
    JobRequestQueries queries,
    QuoteSelectionService selection) : ControllerBase
{
    [HttpPost]
    [BlockWhenRestricted]
    [RequireIdempotencyKey]
    [EnableRateLimiting(RateLimits.BookingRequests)]
    public async Task<ActionResult<JobRequestCreated>> Create(CreateJobRequestRequest input,
        [FromServices] IValidator<CreateJobRequestRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var created = await requests.CreateAsync(input, ct).ConfigureAwait(false);
        Response.Headers.Location = $"/api/v1/job-requests/{created.PublicId}";
        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>The customer's requests, newest first; status takes a comma-separated list.</summary>
    [HttpGet]
    public async Task<ActionResult<JobRequestList>> List([FromQuery] string? status, [FromQuery] string? cursor,
        [FromQuery] int? limit, CancellationToken ct) =>
        Ok(await queries.ListMineAsync(status, cursor, limit, RequestLanguage.Of(HttpContext), ct)
            .ConfigureAwait(false));

    [HttpGet("{jobRequestId:guid}")]
    public async Task<ActionResult<JobRequestDetail>> Get(Guid jobRequestId, CancellationToken ct) =>
        Ok(await queries.GetMineAsync(jobRequestId, RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));

    /// <summary>Every price with all its versions; sort = total:asc (default) or rating:desc.</summary>
    [HttpGet("{jobRequestId:guid}/quotes")]
    public async Task<ActionResult<QuoteComparison>> Compare(Guid jobRequestId, [FromQuery] string? sort,
        CancellationToken ct) =>
        Ok(await queries.CompareAsync(jobRequestId, sort, ct).ConfigureAwait(false));

    [HttpPost("{jobRequestId:guid}/quotes/{quoteId:guid}/select")]
    [BlockWhenRestricted]
    [RequireIdempotencyKey]
    public async Task<ActionResult<BookingSummary>> SelectQuote(Guid jobRequestId, Guid quoteId,
        SelectQuoteRequest input, [FromServices] IValidator<SelectQuoteRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var booking = await selection.SelectQuoteAsync(jobRequestId, quoteId, input, ct).ConfigureAwait(false);
        Response.Headers.Location = $"/api/v1/bookings/{booking.PublicId}";
        return StatusCode(StatusCodes.Status201Created, booking);
    }

    [HttpPost("{jobRequestId:guid}/inspection-offers/{offerId:guid}/select")]
    [BlockWhenRestricted]
    [RequireIdempotencyKey]
    public async Task<ActionResult<BookingSummary>> SelectInspection(Guid jobRequestId, Guid offerId,
        SelectInspectionRequest input, [FromServices] IValidator<SelectInspectionRequest> validator,
        CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var booking = await selection.SelectInspectionAsync(jobRequestId, offerId, input, ct).ConfigureAwait(false);
        Response.Headers.Location = $"/api/v1/bookings/{booking.PublicId}";
        return StatusCode(StatusCodes.Status201Created, booking);
    }

    [HttpPost("{jobRequestId:guid}/cancel")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<JobRequestCancelled>> Cancel(Guid jobRequestId, CancelJobRequestRequest input,
        [FromServices] IValidator<CancelJobRequestRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await requests.CancelAsync(jobRequestId, input, ct).ConfigureAwait(false));
    }
}
