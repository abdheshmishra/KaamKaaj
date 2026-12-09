namespace WorkerMarketplace.Core.Quotes;

/// <summary>bkg.QuoteItems — one line of a quote version. Never changed or deleted.</summary>
public sealed class QuoteItem
{
    public long Id { get; set; }
    public long QuoteVersionId { get; set; }
    public short LineNo { get; set; }
    public QuoteItemType ItemType { get; set; }
    public string Description { get; set; } = "";
    public decimal Quantity { get; set; }
    public string? Unit { get; set; }
    public decimal UnitPrice { get; set; }

    /// <summary>Quantity × unit price, rounded to 2 places; worked out by the database.</summary>
    public decimal Amount { get; set; }
}
