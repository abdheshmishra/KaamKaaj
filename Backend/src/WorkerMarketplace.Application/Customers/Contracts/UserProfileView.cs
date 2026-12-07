using System.Text.Json.Serialization;
using WorkerMarketplace.Application.Files.Contracts;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Customers.Contracts;

/// <summary>The signed-in user's own profile (GET and PUT /me/profile).</summary>
public sealed record UserProfileView(
    Guid UserId,
    string? FullName,
    string? Email,
    string? Phone,
    string PreferredLanguage,
    FileLink? Photo,
    UserStatus Status)
{
    /// <summary>Sent as the ETag header, not in the body.</summary>
    [JsonIgnore]
    public string Etag { get; init; } = "";
}
