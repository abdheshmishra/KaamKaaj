namespace WorkerMarketplace.Application.Identity.Contracts;

/// <summary>Staff sign-in step 1 (POST /auth/staff/login): work email and password.</summary>
public sealed record StaffLoginRequest(string? Email, string? Password);
