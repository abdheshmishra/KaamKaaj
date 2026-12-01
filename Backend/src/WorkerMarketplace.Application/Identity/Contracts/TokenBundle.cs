using System.Text.Json.Serialization;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity.Contracts;

/// <summary>
/// Tokens returned by verify-otp, refresh and role switch. Web apps get the refresh token as a cookie, not in the body.
/// </summary>
public sealed record TokenBundle
{
    public required string AccessToken { get; init; }

    public required DateTime AccessTokenExpiresAtUtc { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RefreshToken { get; init; }

    public required DateTime RefreshTokenExpiresAtUtc { get; init; }

    public required Guid SessionId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IsNewUser { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? RoleChoiceSuggested { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public UserSummary? User { get; init; }

    /// <summary>Only sent by PUT /auth/me/active-role.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RoleId? ActiveRole { get; init; }
}
