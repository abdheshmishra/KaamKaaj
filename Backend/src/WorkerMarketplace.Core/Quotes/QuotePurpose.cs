namespace WorkerMarketplace.Core.Quotes;

/// <summary>
/// What a quote is for: the first price for a request, the price after an inspection visit, extra work found while
/// working, or the price of a "starting from" service set on site.
/// </summary>
public enum QuotePurpose
{
    Initial,
    AfterInspection,
    ExtraWork,
    OnSite,
}
