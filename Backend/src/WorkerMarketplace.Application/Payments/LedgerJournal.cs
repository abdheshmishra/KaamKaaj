using WorkerMarketplace.Core.Payments;

namespace WorkerMarketplace.Application.Payments;

/// <summary>
/// One balanced posting to be written by <see cref="Ledger"/>: lines of debits and credits that must add up to the
/// same amount, plus the records they belong to (API_PAYMENTS_ADMIN_SUPPORT §2).
/// </summary>
public sealed class LedgerJournal(string description)
{
    private readonly List<Line> _lines = [];

    public string Description { get; } = description;
    public long? BookingId { get; init; }
    public long? PaymentId { get; init; }
    public long? RefundId { get; init; }
    public long? PayoutId { get; init; }
    public long? SettlementId { get; init; }

    public IReadOnlyList<Line> Lines => _lines;

    public LedgerJournal Debit(LedgerAccountType account, decimal amount, long? providerId = null)
    {
        _lines.Add(new Line(account, providerId, amount, 0));
        return this;
    }

    public LedgerJournal Credit(LedgerAccountType account, decimal amount, long? providerId = null)
    {
        _lines.Add(new Line(account, providerId, 0, amount));
        return this;
    }

    public sealed record Line(LedgerAccountType Account, long? ProviderId, decimal Debit, decimal Credit);
}
