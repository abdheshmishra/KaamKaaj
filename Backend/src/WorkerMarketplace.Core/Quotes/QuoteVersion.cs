using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Quotes;

/// <summary>
/// bkg.QuoteVersions — one price as sent. Amounts, validity, terms and the proposed time never change after it is
/// saved (a database trigger refuses it); only the status and the customer's decision are filled in later.
/// </summary>
public sealed class QuoteVersion : CreationAuditedEntity
{
    public long Id { get; set; }
    public long QuoteId { get; set; }
    public int VersionNo { get; set; }
    public QuoteVersionStatus Status { get; set; } = QuoteVersionStatus.Submitted;

    /// <summary>Worked out by the server from the items: Total = Subtotal - Discount.</summary>
    public decimal Subtotal { get; set; }
    public decimal Discount { get; set; }
    public decimal Total { get; set; }
    public string? EstimatedDuration { get; set; }
    public string? TermsText { get; set; }

    /// <summary>The visit time the provider proposes; required on first quotes for a request.</summary>
    public DateTime? ProposedSlotStart { get; set; }
    public DateTime? ProposedSlotEnd { get; set; }
    public DateTime ValidUntil { get; set; }
    public long SubmittedByUserId { get; set; }
    public DateTime SubmittedAt { get; set; }
    public long? DecidedByUserId { get; set; }
    public DateTime? DecidedAt { get; set; }
    public DecisionChannel? DecisionChannel { get; set; }
}
