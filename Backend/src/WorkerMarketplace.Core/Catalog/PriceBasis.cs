namespace WorkerMarketplace.Core.Catalog;

/// <summary>How a fixed price is counted (required unless the service is quotation-only).</summary>
public enum PriceBasis
{
    Fixed,
    PerUnit,
    PerHour,
    StartingFrom,
}
