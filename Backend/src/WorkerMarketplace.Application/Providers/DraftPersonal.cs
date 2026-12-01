namespace WorkerMarketplace.Application.Providers;

/// <summary>Personal details as entered in an application (stored in DraftJson; do not rename the properties).</summary>
internal sealed record DraftPersonal(string LegalFullName, DateOnly DateOfBirth, string? Gender, long? PhotoFileId,
    string AddressText, int? HomeWardId, string EmergencyContactName, string EmergencyContactPhone,
    string? EmergencyContactRelation);
