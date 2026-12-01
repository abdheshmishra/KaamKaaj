using System.Text.Json.Serialization;

namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>Whether the person is on duty (taking new work).</summary>
public sealed record DutyStatus(string Scope, bool IsOnDuty)
{
    /// <summary>Sent as the ETag header, not in the body.</summary>
    [JsonIgnore]
    public string Etag { get; init; } = "";
}
