namespace WorkerMarketplace.Application.Providers;

/// <summary>Phone numbers as reviewers see them: enough to recognise, not enough to call.</summary>
internal static class PhoneMask
{
    /// <summary>"+9779812345123" becomes "98XX-XXX-123"; anything else becomes null.</summary>
    public static string? Mask(string? e164) =>
        e164 is { Length: 14 } ? $"{e164[4..6]}XX-XXX-{e164[^3..]}" : null;
}
