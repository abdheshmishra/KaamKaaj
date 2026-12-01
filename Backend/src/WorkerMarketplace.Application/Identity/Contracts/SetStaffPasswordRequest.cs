namespace WorkerMarketplace.Application.Identity;

/// <summary>Body of POST /auth/staff/password: the link token and the new password.</summary>
public sealed record SetStaffPasswordRequest(string? Token, string? NewPassword);
