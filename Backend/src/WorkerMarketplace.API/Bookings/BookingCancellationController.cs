using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Bookings.Contracts;

namespace WorkerMarketplace.API.Bookings;

/// <summary>
/// Cancelling before the work starts, for the customer or the provider (individual worker or company admin). The
/// preview shows the fee and the reasons first. Company members ask their company admin.
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/bookings")]
[Produces("application/json")]
[Authorize]
public sealed class BookingCancellationController(BookingCancellationService cancellations) : ControllerBase
{
    [HttpGet("{bookingId:guid}/cancel-preview")]
    public async Task<ActionResult<CancelPreview>> Preview(Guid bookingId, CancellationToken ct) =>
        Ok(await cancellations.PreviewAsync(bookingId, RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));

    [HttpPost("{bookingId:guid}/cancel")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CancelledBooking>> Cancel(Guid bookingId, CancelBookingRequest input,
        [FromServices] IValidator<CancelBookingRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await cancellations.CancelAsync(bookingId, input, ct).ConfigureAwait(false));
    }
}
