using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Providers;

/// <summary>prv.WorkerProfiles — a person who does jobs.</summary>
public sealed class WorkerProfile : AuditedEntity
{
    public long UserId { get; set; }
    public string LegalFullName { get; set; } = "";
    public DateOnly DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string AddressText { get; set; } = "";
    public int? HomeWardId { get; set; }
    public string EmergencyContactName { get; set; } = "";
    public string EmergencyContactPhone { get; set; } = "";
    public string? EmergencyContactRelation { get; set; }
    public byte? ExperienceYears { get; set; }

    /// <summary>Set when an approved KYC round included ID + selfie.</summary>
    public DateTime? IdVerifiedAt { get; set; }

    /// <summary>Not bookable while a changed ID document waits for review.</summary>
    public bool IdChangePendingReview { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
