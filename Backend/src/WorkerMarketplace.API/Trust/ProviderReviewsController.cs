using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Trust;
using WorkerMarketplace.Application.Trust.Contracts;

namespace WorkerMarketplace.API.Trust;

/// <summary>
/// Reviews received (P-19, P-24): individual workers and company admins see their reviews and reply once to each;
/// company members see reviews of their own jobs only.
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/provider/reviews")]
[Produces("application/json")]
public sealed class ProviderReviewsController(ProviderReviewService reviews) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = AccessPolicies.ProviderReviews)]
    public async Task<ActionResult<ProviderReviewPage>> List([FromQuery] string? cursor, [FromQuery] int? limit,
        CancellationToken ct) =>
        Ok(await reviews.ListAsync(cursor, limit, RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));

    [HttpPost("{reviewId:guid}/reply")]
    [Authorize(Policy = AccessPolicies.Provider)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<ReplyPosted>> Reply(Guid reviewId, ReplyToReviewRequest input,
        [FromServices] IValidator<ReplyToReviewRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var reply = await reviews.ReplyAsync(reviewId, input, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, reply);
    }
}
