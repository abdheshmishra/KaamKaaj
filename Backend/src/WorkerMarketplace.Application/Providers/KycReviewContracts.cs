using FluentValidation;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

// Shapes for /admin/kyc-applications and /admin/providers/{id}/badges (API_PAYMENTS_ADMIN_SUPPORT §5).

public sealed record KycQueueQuery(IReadOnlyList<ApplicationType>? Types, IReadOnlyList<ApplicationStatus>? Statuses,
    DateOnly? From, DateOnly? To, bool? Rereview, bool? IdChanged, int Page, int PageSize, bool Descending);

public sealed record KycQueueItem(Guid ApplicationPublicId, ApplicationType Type, bool IsCompanyAdminIdCheck, string? ApplicantName,
    string? CompanyName, string? PhoneMasked, ApplicationStatus Status, DateTime? SubmittedAtUtc, bool Rereview, bool? Bookable,
    string? ReviewerName, int DocumentCount);

public sealed record KycQueue(IReadOnlyList<KycQueueItem> Items, int Page, int PageSize, int TotalCount);

public sealed record KycSearchFilters(IReadOnlyList<ApplicationType>? Type, IReadOnlyList<ApplicationStatus>? Status);

public sealed record KycSearchRequest(string? Q, KycSearchFilters? Filters, int? Page, int? PageSize);

public sealed record PersonRef(Guid UserPublicId, string? Name);

public sealed record KycApplicant(string? LegalFullName, DateOnly? DateOfBirth, int? Age, bool Under18, string? AddressText,
    string? EmergencyContactPhoneMasked, string? PhoneMasked, bool PhoneVerified);

public sealed record KycCompany(string LegalName, string TradeName, string RegistrationNo, string PanVatNo, string OfficeAddressText,
    string ContactPhone, string? Email, string RepresentativeTitle);

public sealed record KycDocumentItem(Guid FileId, KycDocumentType DocumentType, DateTime UploadedAtUtc, string ContentType,
    long SizeBytes, KycReviewStatus ReviewStatus);

public sealed record KycServiceItem(string Service, decimal? Rate, decimal? MinPrice, decimal? MaxPrice);

public sealed record KycCheckItem(string CheckCode, bool Passed, string? CheckedBy, DateTime CheckedAtUtc, string? Note);

public sealed record DiffItem(string Field, string? From, string? To);

public sealed record HistoryEntry(string Status, DateTime AtUtc);

public sealed record KycDetail(Guid ApplicationPublicId, ApplicationType Type, ApplicationStatus Status, PersonRef? Reviewer,
    KycApplicant? Applicant, KycCompany? Company, IReadOnlyList<KycDocumentItem> Documents, IReadOnlyList<string> MissingSlots,
    IReadOnlyList<KycServiceItem> Services, IReadOnlyList<string> ServiceAreas, IReadOnlyList<KycCheckItem> Checks,
    IReadOnlyList<string> SkillBadges, IReadOnlyList<DiffItem>? RereviewDiff, IReadOnlyList<HistoryEntry> History,
    IReadOnlyList<string> AllowedActions, string Etag);

public sealed record StartReviewResult(Guid ApplicationPublicId, ApplicationStatus Status, PersonRef Reviewer, IReadOnlyList<string> AllowedActions);

public sealed record CheckRequest(string? CheckCode, bool? Passed, string? Note);

public sealed record CheckResult(string CheckCode, bool Passed, DateTime CheckedAtUtc);

public sealed record ApproveRequest(string? Note);

public sealed record ApproveResult(Guid ApplicationPublicId, ApplicationStatus Status, IReadOnlyList<string> BadgesGranted);

public sealed record DecisionRequest(ReasonBlock? Reason);

public sealed record DecisionResult(ApplicationStatus Status, DateTime? ReapplyAllowedAfterUtc);

public sealed record BadgeRequest(string? Badge, Guid? CategoryId, string? CheckType, DateOnly? CheckedOn, string? Outcome, string? EvidenceNote);

public sealed record BadgeResult(Guid? BadgePublicId, string? Badge, string? Category, DateTime? GrantedAtUtc, bool BadgeGranted, bool CheckRecorded);

public sealed record RevokeBadgeRequest(ReasonBlock? Reason);

public sealed record RevokeBadgeResult(Guid BadgePublicId, BadgeType Badge, DateTime RevokedAtUtc);

// ---------- input rules ----------

public sealed class CheckRequestValidator : AbstractValidator<CheckRequest>
{
    public static readonly string[] Codes = ["doc-type-valid", "name-dob-match", "selfie-match", "age-18", "no-duplicate"];

    public CheckRequestValidator()
    {
        RuleFor(x => x.CheckCode).NotEmpty().WithErrorCode("REQUIRED").Must(c => c is null || Codes.Contains(c)).WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.Passed).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.Note).MaximumLength(500).WithErrorCode("MAX_LENGTH");
    }
}

public sealed class ApproveRequestValidator : AbstractValidator<ApproveRequest>
{
    public ApproveRequestValidator() => RuleFor(x => x.Note).MaximumLength(1000).WithErrorCode("MAX_LENGTH");
}

public sealed class DecisionRequestValidator : AbstractValidator<DecisionRequest>
{
    public DecisionRequestValidator()
    {
        RuleFor(x => x.Reason).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.Reason).Must(r => r?.Text is { } t && t.Trim().Length is >= 10 and <= 1000)
            .WithErrorCode("REQUIRED").OverridePropertyName("reason.text");
        RuleFor(x => x.Reason!.Code).MaximumLength(50).When(x => x.Reason is not null).WithErrorCode("MAX_LENGTH");
    }
}

public sealed class KycSearchRequestValidator : AbstractValidator<KycSearchRequest>
{
    public KycSearchRequestValidator()
    {
        RuleFor(x => x.Q).NotEmpty().WithErrorCode("REQUIRED").Must(q => q is null || q.Trim().Length is >= 2 and <= 100)
            .WithErrorCode("MIN_LENGTH");
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1).When(x => x.Page is not null).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100).When(x => x.PageSize is not null).WithErrorCode("OUT_OF_RANGE");
    }
}

public sealed class BadgeRequestValidator : AbstractValidator<BadgeRequest>
{
    public BadgeRequestValidator()
    {
        RuleFor(x => x.Badge).Equal("SkillChecked").WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.CategoryId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.CheckType).Must(t => t is "Interview" or "TradeCheck").WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.CheckedOn).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.Outcome).Must(o => o is "Passed" or "NotPassed").WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.EvidenceNote).MaximumLength(500).WithErrorCode("MAX_LENGTH");
    }
}

public sealed class RevokeBadgeRequestValidator : AbstractValidator<RevokeBadgeRequest>
{
    public RevokeBadgeRequestValidator() =>
        RuleFor(x => x.Reason).Must(r => r?.Text is { } t && t.Trim().Length is >= 10 and <= 1000)
            .WithErrorCode("REQUIRED").OverridePropertyName("reason.text");
}
