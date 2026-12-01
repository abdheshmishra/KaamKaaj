using System.Text.Json.Serialization;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

// Request and response bodies for /api/v1/auth (API_AUTH_CATALOG_PROVIDERS §1). Property names become camelCase JSON.

public sealed record SendOtpRequest(OtpPurpose Purpose, string? Phone, string? DeviceId, string? ChallengeId = null);

public sealed record SendOtpResponse(DateTime ExpiresAtUtc, DateTime ResendAvailableAtUtc, int CodeLength);

public sealed record VerifyOtpRequest(
    OtpPurpose Purpose, string? Phone, string? Code, ClientApp? App,
    string? DeviceName, string? Platform, string? DeviceId, string? ChallengeId = null);

public sealed record RefreshRequest(string? RefreshToken);

/// <summary>PUT /auth/me/active-role.</summary>
public sealed record SwitchRoleRequest(RoleId? Role);

/// <summary>GET /auth/sessions.</summary>
public sealed record SessionItem(Guid SessionId, ClientApp App, string? DeviceName, string? Platform, RoleId ActiveRole,
    DateTime CreatedAtUtc, DateTime LastSeenAtUtc, bool IsCurrent);

public sealed record SessionList(IReadOnlyList<SessionItem> Items);

/// <summary>Staff step 1 (POST /auth/staff/login).</summary>
public sealed record StaffLoginRequest(string? Email, string? Password);

public sealed record StaffChallengeResponse(string ChallengeId, string MaskedPhone, DateTime ExpiresAtUtc,
    DateTime ResendAvailableAtUtc);

/// <summary>GET /auth/staff/password-links/{token}.</summary>
public sealed record PasswordLinkInfo(StaffPasswordLinkPurpose Purpose, string MaskedEmail, DateTime ExpiresAtUtc,
    int PasswordMinLength);

/// <summary>POST /auth/staff/password.</summary>
public sealed record SetStaffPasswordRequest(string? Token, string? NewPassword);

public sealed record RoleSummary(RoleId Role);

public sealed record UserSummary(Guid UserId, UserStatus Status, bool ProfileComplete,
    IReadOnlyList<RoleSummary> Roles, RoleId ActiveRole);

/// <summary>Tokens returned by verify-otp and refresh. Web apps get the refresh token as a cookie, not in the body.</summary>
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

    /// <summary>Only on PUT /auth/me/active-role.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RoleId? ActiveRole { get; init; }
}

/// <summary>Result of a sign-in or refresh; the API decides whether the refresh token goes in the body or a cookie.</summary>
public sealed record AuthResult(TokenBundle Tokens, string RefreshToken, ClientApp App)
{
    public bool IsWebApp => App is ClientApp.CustomerWeb or ClientApp.ProviderWeb or ClientApp.AdminWeb;
}

public sealed record TermsStatus(bool AcceptanceRequired, bool AgeConfirmed18);

/// <summary>GET /auth/me. Booking, payment, case and provider details are added when those modules exist.</summary>
public sealed record MeResponse(
    Guid UserId, string? Phone, string? FullName, string PreferredLanguage, UserStatus Status, bool IsStaff,
    bool ProfileComplete, TermsStatus Terms, object? Restriction, IReadOnlyList<RoleSummary> Roles, RoleId ActiveRole,
    IReadOnlyList<object> Outstanding, IReadOnlyList<object> DeletionBlockers, bool CanRequestDeletion,
    IReadOnlyList<string> Permissions, bool MustChangePassword);

/// <summary>What goes into an access token (API_CONTRACT §2 claims).</summary>
public sealed record AccessTokenRequest(Guid UserId, Guid SessionId, RoleId ActiveRole, string Language,
    IReadOnlyList<string> Permissions);

public sealed record AccessToken(string Token, DateTime ExpiresAtUtc);

/// <summary>Creates signed access tokens (JWT); implemented in the API project.</summary>
public interface IAccessTokenIssuer
{
    AccessToken Issue(AccessTokenRequest request);
}
