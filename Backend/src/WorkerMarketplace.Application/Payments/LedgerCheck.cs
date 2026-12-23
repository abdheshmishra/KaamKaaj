using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Payments;

namespace WorkerMarketplace.Application.Payments;

/// <summary>
/// The nightly check of the books: every journal's debits must equal its credits. The posting service already
/// refuses unbalanced journals; this catches anything written another way (a manual SQL fix, a bug). Each journal
/// found is logged as critical for the team to look at.
/// </summary>
public sealed partial class LedgerCheck(IAppDbContext db, ILogger<LedgerCheck> logger)
{
    public async Task<IReadOnlyList<Guid>> FindUnbalancedJournalsAsync(CancellationToken ct)
    {
        var unbalanced = await db.Set<LedgerEntry>().AsNoTracking()
            .GroupBy(e => e.JournalId)
            .Where(g => g.Sum(e => e.Debit) != g.Sum(e => e.Credit))
            .Select(g => g.Key)
            .ToListAsync(ct).ConfigureAwait(false);
        foreach (var journalId in unbalanced)
        {
            LogUnbalanced(journalId);
        }

        return unbalanced;
    }

    [LoggerMessage(Level = LogLevel.Critical,
        Message = "Ledger journal {JournalId} is not balanced (debits differ from credits); it needs a reversal and a correct posting")]
    private partial void LogUnbalanced(Guid journalId);
}
