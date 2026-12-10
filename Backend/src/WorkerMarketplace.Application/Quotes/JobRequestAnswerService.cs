using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Communication;
using WorkerMarketplace.Application.Companies;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Quotes.Contracts;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Quotes;

/// <summary>
/// An invited provider answers a request once: with a price, an offer to inspect first, or "not interested".
/// A price can be changed with a new version while the customer hasn't chosen yet; an inspection offer can be taken
/// back. Individual workers answer for themselves, company admins for their company.
/// </summary>
public sealed class JobRequestAnswerService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    CurrentProviderLookup providers,
    CurrentCompanyLookup companies,
    QuoteVersions versions,
    BookingQuoteLinks links,
    BookingQuoteService bookingQuotes,
    OutboxWriter outbox)
{
    /// <summary>POST /job-requests/{id}/decline.</summary>
    public async Task<JobRequestDeclined> DeclineAsync(Guid jobRequestId, DeclineJobRequestRequest input,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (_, request, recipient) = await InvitationAsync(jobRequestId, ct).ConfigureAwait(false);
        EnsureOpen(request);
        EnsureNotAnswered(recipient);
        if (!string.IsNullOrWhiteSpace(input.ReasonCode))
        {
            recipient.DeclineReasonCodeId = await db.Set<ReasonCode>()
                                                .Where(r => r.ListCode == ReasonLists.ProviderReject
                                                            && r.Code == input.ReasonCode && r.IsActive)
                                                .Select(r => (int?)r.Id)
                                                .FirstOrDefaultAsync(ct).ConfigureAwait(false)
                                            ?? throw FieldErrors.Invalid("reasonCode", "INVALID_VALUE",
                                                "Please choose a reason from the list.");
        }

        recipient.Response = RecipientResponse.Declined;
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return new JobRequestDeclined(request.PublicId, recipient.Response);
    }

    /// <summary>POST /job-requests/{id}/quotes: the first price (version 1), with a proposed visit time.</summary>
    public async Task<QuoteVersionView> SubmitQuoteAsync(Guid jobRequestId, QuoteInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (provider, request, recipient) = await InvitationAsync(jobRequestId, ct).ConfigureAwait(false);
        EnsureOpen(request);
        EnsureNotAnswered(recipient);
        versions.Check(input);
        versions.CheckProposedTime(request, input.ProposedSlotStartUtc, input.ProposedSlotEndUtc);

        var quote = new Quote { JobRequestId = request.Id, ProviderId = provider.Id, Purpose = QuotePurpose.Initial };
        QuoteVersion? version = null;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            db.Set<Quote>().Add(quote);
            await db.SaveChangesAsync(attemptToken).ConfigureAwait(false);
            version = await versions.AddAsync(quote, input, currentUser.RequireUserId(), attemptToken)
                .ConfigureAwait(false);
            recipient.Response = RecipientResponse.Quoted;
            MarkAnswered(request);
            outbox.Add("quote.received", new { jobRequestId = request.PublicId, quoteId = quote.PublicId },
                "quote.received:" + quote.PublicId);
            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        return await versions.ViewAsync(quote, version!, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// POST /quotes/{quoteId}/versions: a changed price. The earlier version stays exactly as it was, marked
    /// superseded. A price that is already on a booking follows the booking's rules.
    /// </summary>
    public async Task<RevisedQuote> ReviseQuoteAsync(Guid quoteId, QuoteInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var provider = await ApprovedProviderAsync(ct).ConfigureAwait(false);
        var quote = await db.Set<Quote>().FirstOrDefaultAsync(q => q.PublicId == quoteId, ct).ConfigureAwait(false);
        if (quote is null || quote.ProviderId != provider.Id)
        {
            throw quote is not null && provider.Type == ProviderType.Company
                ? await companies.DenyOtherCompanyAsync("Quote", quoteId, ct).ConfigureAwait(false)
                : AppException.NotFound();
        }

        var booking = await links.BookingOfAsync(quote, ct).ConfigureAwait(false);
        if (booking is not null)
        {
            return await bookingQuotes.ReviseAsync(quote, booking.PublicId, input, ct).ConfigureAwait(false);
        }

        var request = await db.Set<JobRequest>().FirstAsync(r => r.Id == quote.JobRequestId, ct)
            .ConfigureAwait(false);
        EnsureOpen(request);
        versions.Check(input);
        versions.CheckProposedTime(request, input.ProposedSlotStartUtc, input.ProposedSlotEndUtc);

        QuoteVersion? version = null;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            version = await versions.AddAsync(quote, input, currentUser.RequireUserId(), attemptToken)
                .ConfigureAwait(false);
            outbox.Add("quote.revised",
                new { jobRequestId = request.PublicId, quoteId = quote.PublicId, version.VersionNo },
                $"quote.revised:{quote.PublicId}:{version.VersionNo}");
            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        return new RevisedQuote(await versions.ViewAsync(quote, version!, ct).ConfigureAwait(false), null);
    }

    /// <summary>
    /// POST /job-requests/{id}/inspection-offers: offer to come and look first, for the service's inspection fee.
    /// </summary>
    public async Task<InspectionOfferView> OfferInspectionAsync(Guid jobRequestId, InspectionOfferInput input,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (provider, request, recipient) = await InvitationAsync(jobRequestId, ct).ConfigureAwait(false);
        EnsureOpen(request);
        EnsureNotAnswered(recipient);
        var fee = await db.Set<Service>().Where(s => s.Id == request.ServiceId).Select(s => s.InspectionFee)
            .FirstAsync(ct).ConfigureAwait(false) ?? throw QuoteErrors.NoInspectionFee();
        versions.CheckProposedTime(request, input.ProposedSlotStartUtc, input.ProposedSlotEndUtc);

        var offer = new InspectionOffer
        {
            JobRequestId = request.Id,
            ProviderId = provider.Id,
            Fee = fee,
            TermsText = input.TermsText!.Trim(),
            ValidUntil = request.ExpiresAt,
            ProposedSlotStart = input.ProposedSlotStartUtc!.Value.ToUniversalTime(),
            ProposedSlotEnd = input.ProposedSlotEndUtc!.Value.ToUniversalTime(),
        };
        db.Set<InspectionOffer>().Add(offer);
        recipient.Response = RecipientResponse.InspectionOffered;
        MarkAnswered(request);
        outbox.Add("inspection-offer.received", new { jobRequestId = request.PublicId, offerId = offer.PublicId },
            "inspection-offer.received:" + offer.PublicId);
        await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);
        return ViewOf(offer);
    }

    /// <summary>
    /// POST /job-requests/{id}/inspection-offers/{offerId}/withdraw: only while the customer hasn't chosen it. The
    /// provider's one answer stays used.
    /// </summary>
    public async Task<InspectionOfferView> WithdrawOfferAsync(Guid jobRequestId, Guid offerId, CancellationToken ct)
    {
        var (provider, request, _) = await InvitationAsync(jobRequestId, ct).ConfigureAwait(false);
        var offer = await db.Set<InspectionOffer>()
                        .FirstOrDefaultAsync(o => o.PublicId == offerId && o.JobRequestId == request.Id
                                                                        && o.ProviderId == provider.Id, ct)
                        .ConfigureAwait(false)
                    ?? throw AppException.NotFound();
        if (offer.Status != InspectionOfferStatus.Offered)
        {
            throw QuoteErrors.OfferGone();
        }

        offer.Status = InspectionOfferStatus.Withdrawn;
        outbox.Add("inspection-offer.withdrawn", new { jobRequestId = request.PublicId, offerId = offer.PublicId },
            "inspection-offer.withdrawn:" + offer.PublicId);
        await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);
        return ViewOf(offer);
    }

    internal static InspectionOfferView ViewOf(InspectionOffer offer) =>
        new(offer.PublicId, offer.Fee, offer.Status, offer.ValidUntil, offer.TermsText, offer.ProposedSlotStart,
            offer.ProposedSlotEnd);

    /// <summary>
    /// The request and the caller's invitation. Providers who weren't invited get 404; a company admin looking at
    /// another company's request is also logged.
    /// </summary>
    private async Task<(Provider Provider, JobRequest Request, JobRequestRecipient Recipient)> InvitationAsync(
        Guid jobRequestId, CancellationToken ct)
    {
        var provider = await ApprovedProviderAsync(ct).ConfigureAwait(false);
        var request = await db.Set<JobRequest>().FirstOrDefaultAsync(r => r.PublicId == jobRequestId, ct)
            .ConfigureAwait(false);
        var recipient = request is null
            ? null
            : await db.Set<JobRequestRecipient>()
                .FirstOrDefaultAsync(r => r.JobRequestId == request.Id && r.ProviderId == provider.Id, ct)
                .ConfigureAwait(false);
        if (request is null || recipient is null)
        {
            throw request is not null && provider.Type == ProviderType.Company
                ? await companies.DenyOtherCompanyAsync("JobRequest", jobRequestId, ct).ConfigureAwait(false)
                : AppException.NotFound();
        }

        return (provider, request, recipient);
    }

    /// <summary>Suspended or not-yet-approved providers can't answer requests.</summary>
    private async Task<Provider> ApprovedProviderAsync(CancellationToken ct)
    {
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        if (provider.Status != ProviderStatus.Approved)
        {
            throw new AppException(ErrorKind.Forbidden, ErrorCodes.ProviderNotApproved,
                "Your provider account can't answer requests right now.");
        }

        return provider;
    }

    private void EnsureOpen(JobRequest request)
    {
        var expired = request.ExpiresAt <= clock.UtcNow.UtcDateTime;
        if (request.Status is not (JobRequestStatus.Open or JobRequestStatus.QuotesReceived) || expired)
        {
            throw QuoteErrors.Closed(expired && request.Status != JobRequestStatus.Cancelled
                ? JobRequestStatus.Expired
                : request.Status);
        }
    }

    private static void EnsureNotAnswered(JobRequestRecipient recipient)
    {
        if (recipient.Response != RecipientResponse.Pending)
        {
            throw QuoteErrors.AnsweredAlready();
        }
    }

    private static void MarkAnswered(JobRequest request)
    {
        if (request.Status == JobRequestStatus.Open)
        {
            request.Status = JobRequestStatus.QuotesReceived;
        }
    }
}
