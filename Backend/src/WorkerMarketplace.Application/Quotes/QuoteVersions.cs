using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Quotes.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Quotes;

/// <summary>
/// Saving a new quote version (totals worked out here, never taken from the app) and showing versions as they were
/// sent. Versions are never edited: a change is always a new version.
/// </summary>
public sealed class QuoteVersions(IAppDbContext db, IClock clock, IOptions<QuoteOptions> options)
{
    /// <summary>
    /// Adds the next version of the quote with its lines. The quote must already be saved (it needs its Id).
    /// The previous version still waiting for an answer is marked superseded.
    /// </summary>
    internal async Task<QuoteVersion> AddAsync(Quote quote, QuoteInput input, long providerUserId,
        CancellationToken ct)
    {
        var now = clock.UtcNow.UtcDateTime;
        var lines = input.Items!
            .Select((line, index) => new QuoteItem
            {
                LineNo = (short)(index + 1),
                ItemType = Enum.Parse<QuoteItemType>(line.ItemType!),
                Description = line.Description!.Trim(),
                Quantity = line.Quantity!.Value,
                Unit = string.IsNullOrWhiteSpace(line.Unit) ? null : line.Unit.Trim(),
                UnitPrice = line.UnitPrice!.Value,
            })
            .ToList();
        var subtotal = lines.Sum(AmountOf);
        var discount = input.Discount ?? 0;
        if (discount > subtotal)
        {
            throw FieldErrors.Invalid("discount", "INVALID_VALUE", "The discount can't be more than the subtotal.");
        }

        if (quote.CurrentVersionNo > 0)
        {
            var waiting = await db.Set<QuoteVersion>()
                .Where(v => v.QuoteId == quote.Id && v.Status == QuoteVersionStatus.Submitted)
                .ToListAsync(ct).ConfigureAwait(false);
            waiting.ForEach(v => v.Status = QuoteVersionStatus.Superseded);
        }

        quote.CurrentVersionNo++;
        var version = new QuoteVersion
        {
            QuoteId = quote.Id,
            VersionNo = quote.CurrentVersionNo,
            Subtotal = subtotal,
            Discount = discount,
            Total = subtotal - discount,
            EstimatedDuration = string.IsNullOrWhiteSpace(input.EstimatedDuration)
                ? null
                : input.EstimatedDuration.Trim(),
            TermsText = string.IsNullOrWhiteSpace(input.TermsText) ? null : input.TermsText.Trim(),
            ProposedSlotStart = input.ProposedSlotStartUtc?.ToUniversalTime(),
            ProposedSlotEnd = input.ProposedSlotEndUtc?.ToUniversalTime(),
            ValidUntil = ValidUntil(input.ValidUntilUtc, now),
            SubmittedByUserId = providerUserId,
            SubmittedAt = now,
        };
        db.Set<QuoteVersion>().Add(version);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        foreach (var line in lines)
        {
            line.QuoteVersionId = version.Id;
            db.Set<QuoteItem>().Add(line);
        }

        return version;
    }

    /// <summary>
    /// Checks a quote before anything is saved: the discount is not above the subtotal and the validity is allowed.
    /// Returns the total.
    /// </summary>
    internal decimal Check(QuoteInput input)
    {
        var subtotal = input.Items!.Sum(line => Math.Round(line.Quantity!.Value * line.UnitPrice!.Value, 2,
            MidpointRounding.AwayFromZero));
        if ((input.Discount ?? 0) > subtotal)
        {
            throw FieldErrors.Invalid("discount", "INVALID_VALUE", "The discount can't be more than the subtotal.");
        }

        ValidUntil(input.ValidUntilUtc, clock.UtcNow.UtcDateTime);
        return subtotal - (input.Discount ?? 0);
    }

    /// <summary>
    /// The visit time proposed with a quote or inspection offer: in the future and inside the customer's preferred
    /// window. Selecting the quote books exactly this time.
    /// </summary>
    internal void CheckProposedTime(JobRequest request, DateTime? startInput, DateTime? endInput)
    {
        if (startInput is null || endInput is null)
        {
            throw FieldErrors.Invalid(startInput is null ? "proposedSlotStartUtc" : "proposedSlotEndUtc",
                "REQUIRED", "Please propose a time for the visit.");
        }

        var start = startInput.Value.ToUniversalTime();
        var end = endInput.Value.ToUniversalTime();
        if (start <= clock.UtcNow.UtcDateTime)
        {
            throw FieldErrors.Invalid("proposedSlotStartUtc", "IN_THE_PAST", "Please propose a time in the future.");
        }

        if (start < request.PreferredFrom || end > request.PreferredTo)
        {
            throw FieldErrors.Invalid("proposedSlotStartUtc", "OUTSIDE_WINDOW",
                "Please propose a time inside the customer's preferred dates.");
        }
    }

    /// <summary>Every version of each quote, oldest first, with their lines.</summary>
    internal async Task<Dictionary<long, List<QuoteVersionView>>> ViewsOfAsync(IReadOnlyCollection<Quote> quotes,
        CancellationToken ct)
    {
        var quoteIds = quotes.Select(q => q.Id).ToList();
        var versions = await db.Set<QuoteVersion>().AsNoTracking()
            .Where(v => quoteIds.Contains(v.QuoteId))
            .OrderBy(v => v.VersionNo)
            .ToListAsync(ct).ConfigureAwait(false);
        var versionIds = versions.Select(v => v.Id).ToList();
        var lines = await db.Set<QuoteItem>().AsNoTracking()
            .Where(i => versionIds.Contains(i.QuoteVersionId))
            .OrderBy(i => i.LineNo)
            .ToListAsync(ct).ConfigureAwait(false);

        return quotes.ToDictionary(
            quote => quote.Id,
            quote => versions.Where(v => v.QuoteId == quote.Id)
                .Select(v => ViewOf(quote, v, lines.Where(i => i.QuoteVersionId == v.Id).ToList()))
                .ToList());
    }

    internal async Task<QuoteVersionView> ViewAsync(Quote quote, QuoteVersion version, CancellationToken ct)
    {
        var views = await ViewsOfAsync([quote], ct).ConfigureAwait(false);
        return views[quote.Id].Single(v => v.VersionNo == version.VersionNo);
    }

    private QuoteVersionView ViewOf(Quote quote, QuoteVersion version, List<QuoteItem> lines)
    {
        decimal SumOf(QuoteItemType type) => lines.Where(i => i.ItemType == type).Sum(AmountOf);
        return new QuoteVersionView(
            quote.PublicId,
            quote.Purpose,
            version.VersionNo,
            version.Status,
            lines.Select(i => new QuoteLineView(i.LineNo, i.ItemType, i.Description, i.Quantity, i.Unit,
                i.UnitPrice, AmountOf(i))).ToList(),
            new QuoteSubtotals(SumOf(QuoteItemType.Labour), SumOf(QuoteItemType.Materials),
                SumOf(QuoteItemType.Travel), SumOf(QuoteItemType.Other)),
            version.Subtotal,
            version.Discount,
            version.Total,
            version.EstimatedDuration,
            version.ValidUntil,
            IsExpired: clock.UtcNow.UtcDateTime > version.ValidUntil,
            version.TermsText,
            version.ProposedSlotStart,
            version.ProposedSlotEnd,
            version.SubmittedAt,
            // Only the customer decides on a quote.
            new QuoteDecision(
                version.DecidedByUserId is null ? null : ActorRoles.Customer,
                version.DecidedAt,
                version.DecisionChannel));
    }

    /// <summary>Quantity × unit price, rounded the same way as the database's computed column.</summary>
    private static decimal AmountOf(QuoteItem line) =>
        Math.Round(line.Quantity * line.UnitPrice, 2, MidpointRounding.AwayFromZero);

    private DateTime ValidUntil(DateTime? requested, DateTime now)
    {
        var maxDays = options.Value.ValidityMaxDays;
        if (requested is null)
        {
            return now.AddDays(options.Value.ValidityDefaultDays);
        }

        var validUntil = requested.Value.ToUniversalTime();
        if (validUntil <= now || validUntil > now.AddDays(maxDays))
        {
            throw QuoteErrors.ValidityNotAllowed(maxDays);
        }

        return validUntil;
    }
}
