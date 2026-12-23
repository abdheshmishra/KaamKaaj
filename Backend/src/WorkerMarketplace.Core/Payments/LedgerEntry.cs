using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Payments;

/// <summary>
/// pay.LedgerEntries — one line of a double-entry journal (append-only, FR-PAY-007). Lines with the same
/// <see cref="JournalId"/> are one posting; their debits equal their credits. A mistake is never edited: a reversal
/// journal mirrors it line by line (<see cref="ReversesEntryId"/>) and the right journal is posted after it.
/// </summary>
public sealed class LedgerEntry : CreationAuditedEntity
{
    public long Id { get; set; }
    public Guid JournalId { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public int AccountId { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }

    public long? BookingId { get; set; }
    public long? PaymentId { get; set; }
    public long? RefundId { get; set; }
    public long? PayoutId { get; set; }
    public long? SettlementId { get; set; }

    public long? ReversesEntryId { get; set; }
    public string Description { get; set; } = "";
    public DateTime PostedAt { get; set; }
}
