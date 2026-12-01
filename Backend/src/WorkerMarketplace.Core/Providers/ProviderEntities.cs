using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Providers;

// Providers, workers and companies (SCHEMA_TABLES §5, schema "prv"). A Provider is the bookable party — one individual
// worker or one company. A WorkerProfile is a person who does jobs. Nothing here is public until an admin approves (KYC).

public enum ProviderType { Individual, Company }

public enum ProviderStatus { Draft, Submitted, UnderReview, ChangesRequested, Approved, Rejected, Suspended }

public enum ApplicationType { Individual, Company, Member, IdChange }

public enum ApplicationStatus { Draft, Submitted, UnderReview, ChangesRequested, Approved, Rejected }

public enum KycDocumentType
{
    CitizenshipFront,
    CitizenshipBack,
    NationalIdFront,
    NationalIdBack,
    Selfie,
    CompanyRegistration,
    PanVatCertificate,
    AuthorityLetter,
    SkillCertificate,
    PastWorkPhoto,
}

public enum KycReviewStatus { Pending, Accepted, Rejected }

public enum MemberRole { CompanyAdmin, Member }

public enum MemberStatus { Active, Deactivated }

public enum BadgeType { PhoneVerified, IdVerified, BusinessVerified, SkillChecked }

/// <summary>OutOfRange = the admin changed the price range and this rate no longer fits (not bookable for that service).</summary>
public enum RateStatus { Active, OutOfRange }

/// <summary>prv.Providers</summary>
public sealed class Provider : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public ProviderType Type { get; set; }
    public long OwnerUserId { get; set; }

    /// <summary>"Hari T." (first name + last initial, D-026) or the company's trade name.</summary>
    public string DisplayName { get; set; } = "";
    public ProviderStatus Status { get; set; } = ProviderStatus.Draft;
    public bool IsOnDuty { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public DateTime? ReapplyAllowedAfterUtc { get; set; }
    public decimal? RatingAverage { get; set; }
    public int RatingCount { get; set; }
    public int CompletedJobCount { get; set; }
    public long? ProfilePhotoFileId { get; set; }
    public string? BioEn { get; set; }
    public string? BioNe { get; set; }
    public DateOnly? MemberSince { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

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
    public DateTime? IdVerifiedAtUtc { get; set; }

    /// <summary>UX-27: not bookable while a changed ID document waits for review.</summary>
    public bool IdDocumentChangedPendingReview { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>prv.CompanyProfiles — only for providers of type Company.</summary>
public sealed class CompanyProfile : AuditedEntity
{
    public long ProviderId { get; set; }
    public string LegalName { get; set; } = "";
    public string TradeName { get; set; } = "";
    public string RegistrationNo { get; set; } = "";
    public string PanVatNo { get; set; } = "";
    public string OfficeAddressText { get; set; } = "";
    public int? OfficeWardId { get; set; }

    /// <summary>Shown to customers on active company bookings (UX-18).</summary>
    public string ContactPhone { get; set; } = "";
    public long RepresentativeUserId { get; set; }
    public string RepresentativeTitle { get; set; } = "";
    public string? Email { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>prv.CompanyMembers — one active company per person (FR-COM-010).</summary>
public sealed class CompanyMember : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long CompanyProviderId { get; set; }
    public long UserId { get; set; }
    public MemberRole MemberRole { get; set; }
    public MemberStatus Status { get; set; } = MemberStatus.Active;
    public DateTime JoinedAtUtc { get; set; }
    public DateTime? DeactivatedAtUtc { get; set; }
    public long? DeactivatedByUserId { get; set; }
    public bool IsOnDuty { get; set; }

    /// <summary>Company admins become assignable only after their own ID is verified (UX-19).</summary>
    public bool CanBeAssigned { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>prv.ProviderApplications — one row per KYC submission round.</summary>
public sealed class ProviderApplication : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public ApplicationType Type { get; set; }
    public long ApplicantUserId { get; set; }
    public long? ProviderId { get; set; }
    public long? CompanyProviderId { get; set; }
    public ApplicationStatus Status { get; set; } = ApplicationStatus.Draft;
    public string? CurrentStep { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public DateTime? ReviewStartedAtUtc { get; set; }
    public long? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }

    /// <summary>Link to ops.ReasonCodes; the foreign key is added when that table is created (D-047).</summary>
    public int? DecisionReasonCodeId { get; set; }
    public string? DecisionNote { get; set; }
    public long? PreviousApplicationId { get; set; }

    /// <summary>Re-review rounds keep their changes here until approval; the live, verified data stays in use (T-06).</summary>
    public string? DraftJson { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>prv.KycDocuments — identity and business documents of one round. Files are Restricted.</summary>
public sealed class KycDocument : AuditedEntity
{
    public long Id { get; set; }
    public long ApplicationId { get; set; }
    public long OwnerUserId { get; set; }
    public KycDocumentType DocumentType { get; set; }
    public long FileId { get; set; }
    public KycReviewStatus ReviewStatus { get; set; } = KycReviewStatus.Pending;
    public string? DocumentNumber { get; set; }
    public short? IssueDistrictId { get; set; }

    /// <summary>False once replaced by a newer upload in the same step; the row is kept as history (D-048).</summary>
    public bool IsActive { get; set; } = true;
}

/// <summary>prv.ApplicationChecks — reviewer checklist results (append-only).</summary>
public sealed class ApplicationCheck : CreationAuditedEntity
{
    public long Id { get; set; }
    public long ApplicationId { get; set; }
    public string CheckCode { get; set; } = "";
    public bool Passed { get; set; }
    public long CheckedByUserId { get; set; }
    public DateTime CheckedAtUtc { get; set; }
    public string? Note { get; set; }
}

/// <summary>prv.ProviderBadges — trust labels (FR-TRS-001).</summary>
public sealed class ProviderBadge : AuditedEntity
{
    public long Id { get; set; }
    public long ProviderId { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public BadgeType Badge { get; set; }
    public int? CategoryId { get; set; }
    public long? GrantedByUserId { get; set; }
    public DateTime GrantedAtUtc { get; set; }
    public string? EvidenceNote { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public long? RevokedByUserId { get; set; }
}

/// <summary>prv.ProviderServices — what a provider offers and their rate (history kept).</summary>
public sealed class ProviderService : AuditedEntity
{
    public long ProviderId { get; set; }
    public int ServiceId { get; set; }
    public decimal? Rate { get; set; }
    public RateStatus RateStatus { get; set; } = RateStatus.Active;
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>prv.ProviderServiceAreas — wards a provider works in.</summary>
public sealed class ProviderServiceArea : AuditedEntity
{
    public long ProviderId { get; set; }
    public int WardId { get; set; }

    /// <summary>False when the provider stops serving this ward; the row is kept as history (D-048).</summary>
    public bool IsActive { get; set; } = true;
}

/// <summary>prv.AvailabilityRules — weekly hours in Kathmandu local time.</summary>
public sealed class AvailabilityRule : AuditedEntity
{
    public long Id { get; set; }
    public long ProviderId { get; set; }

    /// <summary>Null = the provider's own hours; set = a company member's hours (UX-17).</summary>
    public long? MemberUserId { get; set; }

    /// <summary>0 = Sunday … 6 = Saturday.</summary>
    public byte DayOfWeek { get; set; }
    public TimeOnly StartLocalTime { get; set; }
    public TimeOnly EndLocalTime { get; set; }

    /// <summary>False once replaced by newer weekly hours; the row is kept as history (D-048).</summary>
    public bool IsActive { get; set; } = true;
}

/// <summary>prv.DaysOff — a worker's day off, or a company-wide closed day (MemberUserId null on a company, Q-05).</summary>
public sealed class DayOff : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long ProviderId { get; set; }

    /// <summary>Set for a company member's (or company admin's) own day off; null for individuals and company closed days.</summary>
    public long? MemberUserId { get; set; }
    public DateOnly LocalDate { get; set; }
    public string? Note { get; set; }

    /// <summary>False once removed; the row is kept as history (D-048).</summary>
    public bool IsActive { get; set; } = true;
}
