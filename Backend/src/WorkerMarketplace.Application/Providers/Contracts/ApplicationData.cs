using WorkerMarketplace.Application.Files.Contracts;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>The values an application currently holds, step by step.</summary>
public sealed record ApplicationData(PersonalView? Personal, IReadOnlyList<DocumentView> Documents,
    IReadOnlyList<ServiceView> Services, int? ExperienceYears, IReadOnlyList<RateView> Rates, IReadOnlyList<int> WardIds,
    IReadOnlyList<DayView> Weekly, CompanyView? Company);

public sealed record PersonalView(string LegalFullName, DateOnly DateOfBirth, string? Gender, FileLink? Photo,
    string AddressText, int? HomeWardId, string EmergencyContactName, string EmergencyContactPhone,
    string? EmergencyContactRelation);

public sealed record DocumentView(KycDocumentType DocumentType, Guid FileId, KycReviewStatus ReviewStatus,
    string? DocumentNumber, short? IssueDistrictId);

public sealed record ServiceView(Guid ServiceId, string Name);

public sealed record RateView(Guid ServiceId, decimal? Rate, RateStatus RateStatus);

public sealed record CompanyView(string LegalName, string TradeName, string RegistrationNo, string PanVatNo,
    string OfficeAddressText, int? OfficeWardId, string ContactPhone, string? Email, string RepresentativeTitle,
    FileLink? Logo);
