namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>The personal details step.</summary>
public sealed record PersonalInput(string? LegalFullName, DateOnly? DateOfBirth, string? Gender, Guid? PhotoUploadId,
    string? AddressText, int? HomeWardId, string? EmergencyContactName, string? EmergencyContactPhone,
    string? EmergencyContactRelation);
