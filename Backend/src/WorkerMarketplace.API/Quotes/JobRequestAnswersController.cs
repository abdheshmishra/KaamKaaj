using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Quotes;
using WorkerMarketplace.Application.Quotes.Contracts;

namespace WorkerMarketplace.API.Quotes;

/// <summary>
/// The provider's side: see a request they were invited to, and answer it once with a price, an offer to inspect
/// first, or "not interested". Prices can be changed with a new version until the customer chooses.
/// Individual workers and company admins only; company members can't quote.
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix)]
[Produces("application/json")]
[Authorize(Policy = AccessPolicies.Provider)]
public sealed class JobRequestAnswersController(JobRequestAnswerService answers, JobRequestQueries queries)
    : ControllerBase
{
    [HttpGet("provider/job-requests/{jobRequestId:guid}")]
    public async Task<ActionResult<ProviderJobRequestView>> Get(Guid jobRequestId, CancellationToken ct) =>
        Ok(await queries.GetForProviderAsync(jobRequestId, RequestLanguage.Of(HttpContext), ct)
            .ConfigureAwait(false));

    [HttpPost("job-requests/{jobRequestId:guid}/decline")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<JobRequestDeclined>> Decline(Guid jobRequestId, DeclineJobRequestRequest input,
        [FromServices] IValidator<DeclineJobRequestRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await answers.DeclineAsync(jobRequestId, input, ct).ConfigureAwait(false));
    }

    [HttpPost("job-requests/{jobRequestId:guid}/quotes")]
    [BlockWhenRestricted]
    [RequireIdempotencyKey]
    public async Task<ActionResult<QuoteVersionView>> SubmitQuote(Guid jobRequestId, QuoteInput input,
        [FromServices] IValidator<QuoteInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var quote = await answers.SubmitQuoteAsync(jobRequestId, input, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, quote);
    }

    [HttpPost("job-requests/{jobRequestId:guid}/inspection-offers")]
    [BlockWhenRestricted]
    [RequireIdempotencyKey]
    public async Task<ActionResult<InspectionOfferView>> OfferInspection(Guid jobRequestId,
        InspectionOfferInput input, [FromServices] IValidator<InspectionOfferInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var offer = await answers.OfferInspectionAsync(jobRequestId, input, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, offer);
    }

    [HttpPost("job-requests/{jobRequestId:guid}/inspection-offers/{offerId:guid}/withdraw")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<InspectionOfferView>> WithdrawOffer(Guid jobRequestId, Guid offerId,
        CancellationToken ct) =>
        Ok(await answers.WithdrawOfferAsync(jobRequestId, offerId, ct).ConfigureAwait(false));

    /// <summary>A changed price: always a new version; earlier versions never change.</summary>
    [HttpPost("quotes/{quoteId:guid}/versions")]
    [BlockWhenRestricted]
    [RequireIdempotencyKey]
    public async Task<ActionResult<RevisedQuote>> ReviseQuote(Guid quoteId, QuoteInput input,
        [FromServices] IValidator<QuoteInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var revised = await answers.ReviseQuoteAsync(quoteId, input, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, revised);
    }
}
