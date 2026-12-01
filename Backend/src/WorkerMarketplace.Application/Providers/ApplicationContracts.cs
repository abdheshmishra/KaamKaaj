using System.Globalization;
using System.Text.Json.Serialization;
using FluentValidation;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

// Shapes for /provider-applications (API_AUTH_CATALOG_PROVIDERS §6).

public sealed record StartApplicationRequest(ApplicationType? Type);

public sealed record StepState(string Step, string State);

public sealed record ApplicationDecision(ApplicationStatus Status, object? Reason, string? Note, DateTime? ReviewedAtUtc);

public sealed record ApplicationHistoryItem(Guid ApplicationId, ApplicationStatus Status, DateTime? SubmittedAtUtc,
    DateTime? ReviewedAtUtc, string? Reason);

public sealed record PersonalView(string LegalFullName, DateOnly DateOfBirth, string? Gender, FileLink? Photo, string AddressText,
    int? HomeWardId, string EmergencyContactName, string EmergencyContactPhone, string? EmergencyContactRelation);

public sealed record DocumentView(KycDocumentType DocumentType, Guid FileId, KycReviewStatus ReviewStatus, string? DocumentNumber,
    short? IssueDistrictId);

public sealed record ServiceView(Guid ServiceId, string Name);

public sealed record RateView(Guid ServiceId, decimal? Rate, RateStatus RateStatus);

public sealed record RangeView(string Start, string End);

public sealed record DayView(int DayOfWeek, IReadOnlyList<RangeView> Ranges);

public sealed record CompanyView(string LegalName, string TradeName, string RegistrationNo, string PanVatNo, string OfficeAddressText,
    int? OfficeWardId, string ContactPhone, string? Email, string RepresentativeTitle, FileLink? Logo);

public sealed record ApplicationData(PersonalView? Personal, IReadOnlyList<DocumentView> Documents, IReadOnlyList<ServiceView> Services,
    int? ExperienceYears, IReadOnlyList<RateView> Rates, IReadOnlyList<int> WardIds, IReadOnlyList<DayView> Weekly, CompanyView? Company);

public sealed record ApplicationView(Guid ApplicationId, ApplicationType Type, ApplicationStatus Status, string? CurrentStep,
    Guid? ProviderId, Guid? CompanyId, Guid? PreviousApplicationId, IReadOnlyList<StepState> Steps, DateTime? SubmittedAtUtc,
    ApplicationDecision? Decision, DateTime? ReapplyAllowedFromUtc, ApplicationData Data, bool IsReReview,
    IReadOnlyList<ApplicationHistoryItem> History)
{
    [JsonIgnore]
    public string Etag { get; init; } = "";
}

public sealed record ApplicationSummary(Guid ApplicationId, ApplicationType Type, ApplicationStatus Status, string? CurrentStep,
    DateTime? SubmittedAtUtc, DateTime? ReapplyAllowedFromUtc);

public sealed record MyApplications(IReadOnlyList<ApplicationSummary> Items, object? PendingInvitation);

public sealed record PersonalInput(string? LegalFullName, DateOnly? DateOfBirth, string? Gender, Guid? PhotoUploadId,
    string? AddressText, int? HomeWardId, string? EmergencyContactName, string? EmergencyContactPhone,
    string? EmergencyContactRelation);

public sealed record DocumentsInput(string? IdDocumentKind, Guid? FrontUploadId, Guid? BackUploadId, Guid? SelfieUploadId,
    string? DocumentNumber, short? IssueDistrictId, bool? ConsentGiven);

public sealed record ServicePick(Guid? ServiceId);

public sealed record EvidenceInput(string? Kind, Guid? UploadId);

public sealed record ServicesInput(IReadOnlyList<ServicePick>? Services, int? ExperienceYears, IReadOnlyList<EvidenceInput>? Evidence);

public sealed record RateInput(Guid? ServiceId, decimal? Rate);

public sealed record RatesInput(IReadOnlyList<RateInput>? Rates);

public sealed record AreasInput(IReadOnlyList<int>? WardIds);

public sealed record RangeInput(string? Start, string? End);

public sealed record DayInput(int? DayOfWeek, IReadOnlyList<RangeInput>? Ranges);

public sealed record AvailabilityInput(IReadOnlyList<DayInput>? Weekly);

public sealed record CompanyInput(string? LegalName, string? TradeName, string? RegistrationNo, string? PanVatNo,
    string? OfficeAddressText, int? OfficeWardId, string? ContactPhone, string? Email, string? RepresentativeTitle, Guid? LogoUploadId);

public sealed record CompanyDocumentsInput(Guid? RegistrationCertificateUploadId, Guid? PanVatCertificateUploadId,
    Guid? AuthorityLetterUploadId, bool? ConsentGiven);

public sealed record SubmitApplicationRequest(string? ProviderAgreementVersion, bool? ConfirmInformationTrue);

/// <summary>Terms versions the user must accept (T-03). Section "Terms". Real versions come with the owner's legal texts.</summary>
public sealed class TermsOptions
{
    public const string Section = "Terms";

    public string ProviderAgreementVersion { get; set; } = "";
}

// ---------- input rules ----------

public sealed class StartApplicationRequestValidator : AbstractValidator<StartApplicationRequest>
{
    public StartApplicationRequestValidator() => RuleFor(x => x.Type).NotNull().WithErrorCode("REQUIRED");
}

public sealed class PersonalInputValidator : AbstractValidator<PersonalInput>
{
    public static readonly string[] Genders = ["Female", "Male", "Other", "PreferNotToSay"];

    public PersonalInputValidator()
    {
        RuleFor(x => x.LegalFullName).NotEmpty().WithErrorCode("REQUIRED")
            .Must(n => n is null || n.Trim().Length is >= 2 and <= 150).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.DateOfBirth).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.Gender).Must(g => g is null || Genders.Contains(g)).WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.AddressText).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(300).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.HomeWardId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.EmergencyContactName).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(150).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.EmergencyContactPhone).NotEmpty().WithErrorCode("REQUIRED")
            .Must(p => p is null || PhoneNumber.TryNormalise(p, out _)).WithErrorCode("PHONE_INVALID");
        RuleFor(x => x.EmergencyContactRelation).MaximumLength(50).WithErrorCode("MAX_LENGTH");
    }
}

public sealed class DocumentsInputValidator : AbstractValidator<DocumentsInput>
{
    public DocumentsInputValidator()
    {
        RuleFor(x => x.IdDocumentKind).NotEmpty().WithErrorCode("REQUIRED")
            .Must(k => k is null or "Citizenship" or "NationalId").WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.FrontUploadId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.BackUploadId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.SelfieUploadId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.DocumentNumber).NotEmpty().WithErrorCode("REQUIRED")
            .Must(n => n is null || n.Trim().Length >= 3).WithErrorCode("MIN_LENGTH")
            .MaximumLength(50).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.IssueDistrictId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.ConsentGiven).Equal(true).WithErrorCode("REQUIRED");
    }
}

public sealed class ServicesInputValidator : AbstractValidator<ServicesInput>
{
    public static readonly string[] EvidenceKinds = ["SkillCertificate", "PastWorkPhoto"];

    public ServicesInputValidator()
    {
        RuleFor(x => x.Services).NotEmpty().WithErrorCode("REQUIRED");
        RuleForEach(x => x.Services).Must(s => s.ServiceId is not null).WithErrorCode("REQUIRED");
        RuleFor(x => x.ExperienceYears).InclusiveBetween(0, 60).When(x => x.ExperienceYears is not null).WithErrorCode("OUT_OF_RANGE");
        RuleForEach(x => x.Evidence).Must(e => e.UploadId is not null && EvidenceKinds.Contains(e.Kind)).WithErrorCode("INVALID_FORMAT");
    }
}

public sealed class RatesInputValidator : AbstractValidator<RatesInput>
{
    public RatesInputValidator()
    {
        RuleFor(x => x.Rates).NotNull().WithErrorCode("REQUIRED");
        RuleForEach(x => x.Rates).Must(r => r.ServiceId is not null && r.Rate is > 0 && decimal.Round(r.Rate.Value, 2) == r.Rate.Value)
            .WithErrorCode("OUT_OF_RANGE");
    }
}

public sealed class AreasInputValidator : AbstractValidator<AreasInput>
{
    public AreasInputValidator() => RuleFor(x => x.WardIds).NotEmpty().WithErrorCode("REQUIRED");
}

public sealed class AvailabilityInputValidator : AbstractValidator<AvailabilityInput>
{
    public AvailabilityInputValidator()
    {
        RuleFor(x => x.Weekly).NotNull().WithErrorCode("REQUIRED");
        RuleForEach(x => x.Weekly).Must(d => d.DayOfWeek is >= 0 and <= 6).WithErrorCode("OUT_OF_RANGE");
    }

    /// <summary>"HH:mm" on a 30-minute grid.</summary>
    public static TimeOnly? ParseTime(string? text) =>
        TimeOnly.TryParseExact(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : null;
}

public sealed class CompanyInputValidator : AbstractValidator<CompanyInput>
{
    public CompanyInputValidator()
    {
        RuleFor(x => x.LegalName).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(200).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.TradeName).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(150).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.RegistrationNo).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(50).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.PanVatNo).NotEmpty().WithErrorCode("REQUIRED")
            .Matches("^[0-9]{9}$").WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.OfficeAddressText).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(300).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.OfficeWardId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.ContactPhone).NotEmpty().WithErrorCode("REQUIRED")
            .Must(p => p is null || PhoneNumber.TryNormalise(p, out _)).WithErrorCode("PHONE_INVALID");
        RuleFor(x => x.Email).MaximumLength(256).WithErrorCode("MAX_LENGTH")
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email)).WithErrorCode("EMAIL_INVALID");
        RuleFor(x => x.RepresentativeTitle).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(100).WithErrorCode("MAX_LENGTH");
    }
}

public sealed class CompanyDocumentsInputValidator : AbstractValidator<CompanyDocumentsInput>
{
    public CompanyDocumentsInputValidator()
    {
        RuleFor(x => x.RegistrationCertificateUploadId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.PanVatCertificateUploadId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.AuthorityLetterUploadId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.ConsentGiven).Equal(true).WithErrorCode("REQUIRED");
    }
}

public sealed class SubmitApplicationRequestValidator : AbstractValidator<SubmitApplicationRequest>
{
    public SubmitApplicationRequestValidator()
    {
        RuleFor(x => x.ProviderAgreementVersion).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(20).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.ConfirmInformationTrue).Equal(true).WithErrorCode("REQUIRED");
    }
}
