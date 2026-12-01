using System.Text.Json.Serialization;

namespace WorkerMarketplace.Application.Catalog.Contracts;

/// <summary>
/// Answer to activate/deactivate. Deactivating says how many active bookings continue and where to see them.
/// </summary>
public sealed record StateResult(bool IsActive)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? CategoryPublicId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ActiveBookingsContinuing { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DrillDown? BookingsDrillDown { get; init; }
}

/// <summary>Where the admin website can list the affected records.</summary>
public sealed record DrillDown(string Resource, string Query);
