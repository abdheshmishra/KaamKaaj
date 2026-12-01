using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>Everything a reviewer needs to decide on one application.</summary>
public sealed record KycDetail(Guid ApplicationPublicId, ApplicationType Type, ApplicationStatus Status,
    PersonRef? Reviewer, KycApplicant? Applicant, KycCompany? Company, IReadOnlyList<KycDocumentItem> Documents,
    IReadOnlyList<string> MissingSlots, IReadOnlyList<KycServiceItem> Services, IReadOnlyList<string> ServiceAreas,
    IReadOnlyList<KycCheckItem> Checks, IReadOnlyList<string> SkillBadges, IReadOnlyList<DiffItem>? RereviewDiff,
    IReadOnlyList<HistoryEntry> History, IReadOnlyList<string> AllowedActions, string Etag);

public sealed record KycApplicant(string? LegalFullName, DateOnly? DateOfBirth, int? Age, bool Under18,
    string? AddressText, string? EmergencyContactPhoneMasked, string? PhoneMasked, bool PhoneVerified);

public sealed record KycCompany(string LegalName, string TradeName, string RegistrationNo, string PanVatNo,
    string OfficeAddressText, string ContactPhone, string? Email, string RepresentativeTitle);

public sealed record KycDocumentItem(Guid FileId, KycDocumentType DocumentType, DateTime UploadedAtUtc,
    string ContentType, long SizeBytes, KycReviewStatus ReviewStatus);

public sealed record KycServiceItem(string Service, decimal? Rate, decimal? MinPrice, decimal? MaxPrice);

public sealed record KycCheckItem(string CheckCode, bool Passed, string? CheckedBy, DateTime CheckedAtUtc, string? Note);

/// <summary>One value a re-review round would change.</summary>
public sealed record DiffItem(string Field, string? From, string? To);

public sealed record HistoryEntry(string Status, DateTime AtUtc);
