namespace WorkerMarketplace.Application.Quotes;

/// <summary>Quote settings, read from the "Quotes" configuration section until system settings exist.</summary>
public sealed class QuoteOptions
{
    public const string Section = "Quotes";

    /// <summary>How long a request for quotes stays open.</summary>
    public int JobRequestExpiryDays { get; set; } = 7;

    /// <summary>How many providers are invited to answer one request.</summary>
    public int MaxRecipients { get; set; } = 5;

    /// <summary>How long a price stays valid when the provider doesn't say.</summary>
    public int ValidityDefaultDays { get; set; } = 7;

    /// <summary>The longest a price can stay valid.</summary>
    public int ValidityMaxDays { get; set; } = 30;

    /// <summary>The most lines one quote can have.</summary>
    public int MaxLines { get; set; } = 50;

    /// <summary>The most photos a customer can add to a request.</summary>
    public int MaxPhotos { get; set; } = 5;

    /// <summary>After the customer asks for a new price, the provider has this long to send it.</summary>
    public int NewPriceHours { get; set; } = 24;

    /// <summary>The job ends when the customer turns down this many main prices.</summary>
    public int MaxRejectedPrices { get; set; } = 3;
}
