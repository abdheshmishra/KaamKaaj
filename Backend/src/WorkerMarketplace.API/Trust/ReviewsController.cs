using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Trust;
using WorkerMarketplace.Application.Trust.Contracts;

namespace WorkerMarketplace.API.Trust;

/// <summary>
/// The customer's reviews: writing one for a completed job, the reviews they wrote, and jobs still waiting for one.
/// A provider's public reviews are under <c>/providers/{id}/reviews</c>.
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix)]
[Produces("application/json")]
[Authorize(Policy = AccessPolicies.Customer)]
public sealed class ReviewsController(ReviewService reviews) : ControllerBase
{
    [HttpPost("bookings/{bookingId:guid}/review")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<ReviewWritten>> Write(Guid bookingId, WriteReviewRequest input,
        [FromServices] IValidator<WriteReviewRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var review = await reviews.WriteAsync(bookingId, input, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, review);
    }

    [HttpGet("me/reviews")]
    public async Task<ActionResult<BookingPage<MyReview>>> Mine([FromQuery] string? cursor, [FromQuery] int? limit,
        CancellationToken ct) =>
        Ok(await reviews.MineAsync(cursor, limit, RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));

    [HttpGet("me/reviews/pending")]
    public async Task<ActionResult<PendingReviews>> Pending(CancellationToken ct) =>
        Ok(await reviews.PendingAsync(RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));
}
