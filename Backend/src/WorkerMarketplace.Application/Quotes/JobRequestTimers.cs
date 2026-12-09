using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Communication;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Quotes;

/// <summary>
/// Requests for quotes nobody booked in time expire, with every price and offer still waiting on them. Run by the
/// booking timer job (and by hand in tests).
/// </summary>
public sealed class JobRequestTimers(IAppDbContext db, IClock clock, OutboxWriter outbox)
{
    private const int BatchSize = 100;

    /// <summary>Returns how many requests expired.</summary>
    public async Task<int> ExpireRequestsAsync(CancellationToken ct)
    {
        var now = clock.UtcNow.UtcDateTime;
        var expired = await db.Set<JobRequest>()
            .Where(r => (r.Status == JobRequestStatus.Open || r.Status == JobRequestStatus.QuotesReceived)
                        && r.ExpiresAt <= now)
            .OrderBy(r => r.ExpiresAt)
            .Take(BatchSize)
            .ToListAsync(ct).ConfigureAwait(false);
        if (expired.Count == 0)
        {
            return 0;
        }

        var ids = expired.Select(r => r.Id).ToList();
        var waiting = await (from version in db.Set<QuoteVersion>()
                             join quote in db.Set<Quote>() on version.QuoteId equals quote.Id
                             where quote.JobRequestId != null && ids.Contains(quote.JobRequestId.Value)
                                   && version.Status == QuoteVersionStatus.Submitted
                             select version)
            .ToListAsync(ct).ConfigureAwait(false);
        var offers = await db.Set<InspectionOffer>()
            .Where(o => ids.Contains(o.JobRequestId) && o.Status == InspectionOfferStatus.Offered)
            .ToListAsync(ct).ConfigureAwait(false);

        expired.ForEach(r => r.Status = JobRequestStatus.Expired);
        waiting.ForEach(v => v.Status = QuoteVersionStatus.Expired);
        offers.ForEach(o => o.Status = InspectionOfferStatus.Expired);
        foreach (var request in expired)
        {
            outbox.Add("job-request.expired", new { jobRequestId = request.PublicId },
                "job-request.expired:" + request.PublicId);
        }

        // A customer acting at the same moment wins; the next run tries again.
        try
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            return 0;
        }

        return expired.Count;
    }
}
