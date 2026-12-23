using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Payments;

namespace WorkerMarketplace.Application.Payments;

/// <summary>
/// Writes the platform's double-entry books (FR-PAY-007). A journal is added to the caller's pending changes (saved
/// with the business change it belongs to, in one save) and is refused unless its debits equal its credits. Nothing
/// is ever edited: <see cref="ReverseAsync"/> adds a mirror journal, after which the right one is posted.
/// </summary>
public sealed class Ledger(IAppDbContext db, ILedgerAccounts accounts, IClock clock)
{
    public async Task<Guid> PostAsync(LedgerJournal journal, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(journal);
        Check(journal);
        var journalId = Guid.CreateVersion7();
        var postedAt = clock.UtcNow.UtcDateTime;
        foreach (var line in journal.Lines.Where(l => l.Debit + l.Credit != 0))
        {
            db.Set<LedgerEntry>().Add(new LedgerEntry
            {
                JournalId = journalId,
                AccountId = await accounts.IdOfAsync(line.Account, line.ProviderId, ct).ConfigureAwait(false),
                Debit = line.Debit,
                Credit = line.Credit,
                BookingId = journal.BookingId,
                PaymentId = journal.PaymentId,
                RefundId = journal.RefundId,
                PayoutId = journal.PayoutId,
                SettlementId = journal.SettlementId,
                Description = journal.Description,
                PostedAt = postedAt,
            });
        }

        return journalId;
    }

    /// <summary>
    /// Undoes a saved journal by posting its mirror: each debit becomes a credit and the other way round, and each new
    /// line points at the line it undoes (a line can be undone once — unique index). Returns the new journal's id.
    /// </summary>
    public async Task<Guid> ReverseAsync(Guid journalId, string description, CancellationToken ct)
    {
        var lines = await db.Set<LedgerEntry>().AsNoTracking().Where(e => e.JournalId == journalId)
            .OrderBy(e => e.Id).ToListAsync(ct).ConfigureAwait(false);
        if (lines.Count == 0)
        {
            throw new InvalidOperationException($"Journal {journalId} does not exist.");
        }

        var ids = lines.Select(l => l.Id).ToList();
        if (await db.Set<LedgerEntry>().AnyAsync(e => e.ReversesEntryId != null && ids.Contains(e.ReversesEntryId.Value), ct)
                .ConfigureAwait(false))
        {
            throw new InvalidOperationException($"Journal {journalId} has already been reversed.");
        }

        var reversalId = Guid.CreateVersion7();
        var postedAt = clock.UtcNow.UtcDateTime;
        foreach (var line in lines)
        {
            db.Set<LedgerEntry>().Add(new LedgerEntry
            {
                JournalId = reversalId,
                AccountId = line.AccountId,
                Debit = line.Credit,
                Credit = line.Debit,
                BookingId = line.BookingId,
                PaymentId = line.PaymentId,
                RefundId = line.RefundId,
                PayoutId = line.PayoutId,
                SettlementId = line.SettlementId,
                ReversesEntryId = line.Id,
                Description = description,
                PostedAt = postedAt,
            });
        }

        return reversalId;
    }

    /// <summary>Debits minus credits of one account, as saved (positive: the account holds / is owed that much).</summary>
    public async Task<decimal> BalanceAsync(LedgerAccountType type, long? providerId, CancellationToken ct)
    {
        var accountId = await accounts.IdOfAsync(type, providerId, ct).ConfigureAwait(false);
        return await db.Set<LedgerEntry>().Where(e => e.AccountId == accountId)
            .SumAsync(e => e.Debit - e.Credit, ct).ConfigureAwait(false);
    }

    private static void Check(LedgerJournal journal)
    {
        var lines = journal.Lines.Where(l => l.Debit + l.Credit != 0).ToList();
        if (lines.Count < 2)
        {
            throw new InvalidOperationException($"Journal \"{journal.Description}\" needs at least one debit and one credit.");
        }

        foreach (var line in lines)
        {
            if (line.Debit < 0 || line.Credit < 0 || decimal.Round(line.Debit + line.Credit, 2) != line.Debit + line.Credit)
            {
                throw new InvalidOperationException(
                    $"Journal \"{journal.Description}\": amounts must be positive with at most 2 decimals ({line.Account}).");
            }

            if (LedgerAccount.IsProviderAccount(line.Account) != line.ProviderId.HasValue)
            {
                throw new InvalidOperationException(
                    $"Journal \"{journal.Description}\": {line.Account} {(line.ProviderId.HasValue ? "has no" : "needs a")} provider.");
            }
        }

        var debits = lines.Sum(l => l.Debit);
        var credits = lines.Sum(l => l.Credit);
        if (debits != credits)
        {
            throw new InvalidOperationException(
                $"Journal \"{journal.Description}\" is not balanced: debits {debits} ≠ credits {credits}.");
        }
    }
}
