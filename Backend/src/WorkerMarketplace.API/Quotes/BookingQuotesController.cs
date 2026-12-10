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
/// Prices on a booking: the provider sends one after an inspection, on site for a "starting from" service, or for
/// extra work; the customer approves or turns it down; the provider can take back a price still waiting.
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix)]
[Produces("application/json")]
public sealed class BookingQuotesController(
    BookingQuoteService quotes,
    QuoteDecisionService decisions,
    BookingQuoteQuery query) : ControllerBase
{
    /// <summary>Every price on the booking with all versions. Open to both sides of the booking.</summary>
    [HttpGet("bookings/{bookingId:guid}/quotes")]
    [Authorize]
    public async Task<ActionResult<BookingQuoteList>> List(Guid bookingId, CancellationToken ct) =>
        Ok(await query.ListAsync(bookingId, ct).ConfigureAwait(false));

    [HttpPost("bookings/{bookingId:guid}/quotes")]
    [Authorize(Policy = AccessPolicies.Provider)]
    [BlockWhenRestricted]
    [RequireIdempotencyKey]
    public async Task<ActionResult<BookingQuoteAnswer>> Submit(Guid bookingId, BookingQuoteInput input,
        [FromServices] IValidator<BookingQuoteInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var answer = await quotes.SubmitAsync(bookingId, input, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, answer);
    }

    [HttpPost("quotes/{quoteId:guid}/versions/{versionNo:int}/approve")]
    [Authorize(Policy = AccessPolicies.Customer)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<BookingQuoteAnswer>> Approve(Guid quoteId, int versionNo, CancellationToken ct) =>
        Ok(await decisions.ApproveAsync(quoteId, versionNo, ct).ConfigureAwait(false));

    [HttpPost("quotes/{quoteId:guid}/versions/{versionNo:int}/reject")]
    [Authorize(Policy = AccessPolicies.Customer)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<RejectedQuote>> Reject(Guid quoteId, int versionNo, RejectQuoteRequest input,
        [FromServices] IValidator<RejectQuoteRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await decisions.RejectAsync(quoteId, versionNo, input, ct).ConfigureAwait(false));
    }

    [HttpPost("quotes/{quoteId:guid}/versions/{versionNo:int}/withdraw")]
    [Authorize(Policy = AccessPolicies.Provider)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<WithdrawnQuote>> Withdraw(Guid quoteId, int versionNo, WithdrawQuoteRequest input,
        [FromServices] IValidator<WithdrawQuoteRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await quotes.WithdrawAsync(quoteId, versionNo, input, ct).ConfigureAwait(false));
    }
}
