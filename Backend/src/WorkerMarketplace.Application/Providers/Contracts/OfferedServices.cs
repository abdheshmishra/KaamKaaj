using System.Text.Json.Serialization;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>The services a provider offers, with their rates and the allowed price ranges.</summary>
public sealed record OfferedServices(int? ExperienceYears, IReadOnlyList<OfferedService> Items)
{
    /// <summary>Sent as the ETag header, not in the body.</summary>
    [JsonIgnore]
    public string Etag { get; init; } = "";
}

public sealed record OfferedService(Guid ServiceId, string Name, CategoryWithCommission Category,
    BookingMode BookingMode, PriceBasis? PriceBasis, string? UnitName, decimal? MinHours, decimal? MinPrice,
    decimal? MaxPrice, decimal? VisitFee, string? FeeDisclosure, decimal? Rate, RateStatus RateStatus, bool IsActive);

public sealed record CategoryWithCommission(Guid CategoryId, string Name, decimal? CommissionPercent);
