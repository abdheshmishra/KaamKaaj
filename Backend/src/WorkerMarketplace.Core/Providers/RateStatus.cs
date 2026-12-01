namespace WorkerMarketplace.Core.Providers;

/// <summary>
/// OutOfRange = the admin changed the price range and this rate no longer fits
/// (not bookable for that service).
/// </summary>
public enum RateStatus
{
    Active,
    OutOfRange,
}
