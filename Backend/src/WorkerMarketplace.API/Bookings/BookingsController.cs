using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Bookings.Contracts;

namespace WorkerMarketplace.API.Bookings;

/// <summary>
/// Fixed-price bookings. Customers preview the price, send a request and follow their bookings; the provider accepts
/// or declines. Booking status only ever changes through these actions.
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/bookings")]
[Produces("application/json")]
public sealed class BookingsController(
    BookingRequestService requests,
    BookingResponseService responses,
    BookingAssignmentService assignments,
    CustomerBookingQueries customerBookings,
    BookingTimelineQuery timeline) : ControllerBase
{
    [HttpPost("price-preview")]
    [Authorize(Policy = AccessPolicies.Customer)]
    public async Task<ActionResult<BookingPricePreview>> PricePreview(BookingPreviewRequest input,
        [FromServices] IValidator<BookingPreviewRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await requests.PreviewAsync(input, ct).ConfigureAwait(false));
    }

    [HttpPost]
    [Authorize(Policy = AccessPolicies.Customer)]
    [BlockWhenRestricted]
    [RequireIdempotencyKey]
    [EnableRateLimiting(RateLimits.BookingRequests)]
    public async Task<ActionResult<BookingSummary>> Create(CreateBookingRequest input,
        [FromServices] IValidator<CreateBookingRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var booking = await requests.CreateAsync(input, ct).ConfigureAwait(false);
        Response.Headers.Location = $"/api/v1/bookings/{booking.PublicId}";
        return StatusCode(StatusCodes.Status201Created, booking);
    }

    /// <summary>The customer's bookings: group = upcoming (default), past or cancelled.</summary>
    [HttpGet]
    [Authorize(Policy = AccessPolicies.Customer)]
    public async Task<ActionResult<BookingPage<CustomerBookingItem>>> List([FromQuery] string? group,
        [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken ct) =>
        Ok(await customerBookings.ListAsync(group, cursor, limit, RequestLanguage.Of(HttpContext), ct)
            .ConfigureAwait(false));

    [HttpGet("{bookingId:guid}")]
    [Authorize(Policy = AccessPolicies.Customer)]
    public async Task<ActionResult<CustomerBookingDetail>> Get(Guid bookingId, CancellationToken ct)
    {
        var booking = await customerBookings.GetAsync(bookingId, RequestLanguage.Of(HttpContext), ct)
            .ConfigureAwait(false);
        Response.SetETag(booking.Etag);
        return Ok(booking);
    }

    /// <summary>Status history, oldest first. Open to the customer and to the provider side.</summary>
    [HttpGet("{bookingId:guid}/timeline")]
    [Authorize]
    public async Task<ActionResult<BookingPage<TimelineItem>>> Timeline(Guid bookingId, [FromQuery] string? cursor,
        [FromQuery] int? limit, CancellationToken ct) =>
        Ok(await timeline.ListAsync(bookingId, cursor, limit, RequestLanguage.Of(HttpContext), ct)
            .ConfigureAwait(false));

    [HttpPost("{bookingId:guid}/accept")]
    [Authorize(Policy = AccessPolicies.Provider)]
    [BlockWhenRestricted]
    [RequireIdempotencyKey]
    public async Task<ActionResult<BookingSummary>> Accept(Guid bookingId, CancellationToken ct) =>
        Ok(await responses.AcceptAsync(bookingId, ct).ConfigureAwait(false));

    [HttpPost("{bookingId:guid}/reject")]
    [Authorize(Policy = AccessPolicies.Provider)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<BookingSummary>> Reject(Guid bookingId, RejectRequest input,
        [FromServices] IValidator<RejectRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await responses.RejectAsync(bookingId, input, ct).ConfigureAwait(false));
    }

    /// <summary>The company admin picks the team member who does the job.</summary>
    [HttpPost("{bookingId:guid}/assign")]
    [Authorize(Policy = AccessPolicies.CompanyAdmin)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<BookingSummary>> Assign(Guid bookingId, AssignRequest input,
        [FromServices] IValidator<AssignRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await assignments.AssignAsync(bookingId, input, ct).ConfigureAwait(false));
    }

    /// <summary>The company admin moves the job to another member before the first one sets off.</summary>
    [HttpPost("{bookingId:guid}/reassign")]
    [Authorize(Policy = AccessPolicies.CompanyAdmin)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<BookingSummary>> Reassign(Guid bookingId, ReassignRequest input,
        [FromServices] IValidator<ReassignRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await assignments.ReassignAsync(bookingId, input, ct).ConfigureAwait(false));
    }
}
