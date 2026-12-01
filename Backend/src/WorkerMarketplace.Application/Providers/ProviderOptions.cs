namespace WorkerMarketplace.Application.Providers;

/// <summary>Provider settings, read from the "Providers" configuration section.</summary>
public sealed class ProviderOptions
{
    public const string Section = "Providers";

    /// <summary>Days a rejected applicant waits before applying again.</summary>
    public int ReapplyDays { get; set; } = 30;
}
