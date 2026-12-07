namespace WorkerMarketplace.Application.Customers.Contracts;

/// <summary>Body of PUT /me/profile. The phone number can't be changed here.</summary>
public sealed record UserProfileInput(
    string? FullName,
    string? Email,
    string? PreferredLanguage,
    Guid? PhotoUploadId,
    bool? RemovePhoto);
