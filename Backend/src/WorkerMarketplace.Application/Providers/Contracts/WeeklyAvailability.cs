using System.Text.Json.Serialization;

namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>Weekly working hours of a provider (scope Provider) or of one company member (scope Self).</summary>
public sealed record WeeklyAvailability(string Scope, bool FollowsCompanyHours, IReadOnlyList<DayView> Weekly)
{
    /// <summary>Sent as the ETag header, not in the body.</summary>
    [JsonIgnore]
    public string Etag { get; init; } = "";
}
