namespace WorkerMarketplace.Application.Companies.Contracts;

/// <summary>
/// Invite a person by phone. <c>DisplayName</c> is a label for the admin's own list. <c>Resend</c> cancels the
/// pending invitation for the same phone and sends a new one.
/// </summary>
public sealed record InviteRequest(string? PhoneNumber, string? DisplayName, bool? Resend);
