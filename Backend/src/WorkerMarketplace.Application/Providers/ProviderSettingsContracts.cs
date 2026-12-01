using System.Text.Json.Serialization;
using FluentValidation;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

// Shapes for /provider/* settings after approval (API_AUTH_CATALOG_PROVIDERS §7).

public sealed record BadgeItem(Guid BadgeId, BadgeType Badge, string? Category);

public sealed record Bookability(bool IsBookable, IReadOnlyList<string> Reasons, int OutOfRangeServiceCount);

public sealed record OpenApplicationRef(Guid ApplicationId, ApplicationType Type, ApplicationStatus Status);

public sealed record ProviderProfile(Guid ProviderId, ProviderType Type, string DisplayName, ProviderStatus Status, FileLink? Photo,
    string? BioEn, string? BioNe, DateOnly? MemberSince, decimal? RatingAverage, int RatingCount, int CompletedJobCount,
    IReadOnlyList<BadgeItem> Badges, bool? IsOnDuty, Bookability Bookability, OpenApplicationRef? OpenApplication)
{
    [JsonIgnore]
    public string Etag { get; init; } = "";
}

public sealed record ProfileInput(Guid? PhotoUploadId, bool? RemovePhoto, string? BioEn, string? BioNe);

public sealed record CategoryWithCommission(Guid CategoryId, string Name, decimal? CommissionPercent);

public sealed record OfferedService(Guid ServiceId, string Name, CategoryWithCommission Category, BookingMode BookingMode, PriceBasis? PriceBasis,
    string? UnitName, decimal? MinHours, decimal? MinPrice, decimal? MaxPrice, decimal? VisitFee, string? FeeDisclosure, decimal? Rate,
    RateStatus RateStatus, bool IsActive);

public sealed record OfferedServices(int? ExperienceYears, IReadOnlyList<OfferedService> Items)
{
    [JsonIgnore]
    public string Etag { get; init; } = "";
}

public sealed record ServiceChoice(Guid? ServiceId, decimal? Rate);

public sealed record ServicesUpdate(IReadOnlyList<ServiceChoice>? Services, int? ExperienceYears);

public sealed record WardItem(int WardId, byte WardNo, bool IsEnabled);

public sealed record MunicipalityAreas(int MunicipalityId, string MunicipalityName, IReadOnlyList<WardItem> Wards);

public sealed record ServiceAreas(IReadOnlyList<MunicipalityAreas> Items)
{
    [JsonIgnore]
    public string Etag { get; init; } = "";
}

public sealed record WeeklyAvailability(string Scope, bool FollowsCompanyHours, IReadOnlyList<DayView> Weekly)
{
    [JsonIgnore]
    public string Etag { get; init; } = "";
}

public sealed record AvailabilityUpdate(IReadOnlyList<DayInput>? Weekly, bool? FollowCompanyHours);

public sealed record DayOffItem(Guid DayOffId, DateOnly LocalDate, string? Note);

public sealed record DaysOffList(IReadOnlyList<DayOffItem> Items);

public sealed record DaysOffAdded(IReadOnlyList<DayOffItem> Items, int OverlappingBookingCount);

public sealed record DayOffInput(string? Scope, DateOnly? FromDate, DateOnly? ToDate, string? Note);

public sealed record DutyStatus(string Scope, bool IsOnDuty)
{
    [JsonIgnore]
    public string Etag { get; init; } = "";
}

public sealed record DutyInput(bool? IsOnDuty);

// ---------- input rules ----------

public sealed class ProfileInputValidator : AbstractValidator<ProfileInput>
{
    public ProfileInputValidator()
    {
        RuleFor(x => x.BioEn).MaximumLength(500).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.BioNe).MaximumLength(500).WithErrorCode("MAX_LENGTH");
    }
}

public sealed class ServicesUpdateValidator : AbstractValidator<ServicesUpdate>
{
    public ServicesUpdateValidator()
    {
        RuleFor(x => x.Services).NotEmpty().WithErrorCode("REQUIRED");
        RuleForEach(x => x.Services).Must(s => s.ServiceId is not null && (s.Rate is null || (s.Rate > 0 && decimal.Round(s.Rate.Value, 2) == s.Rate.Value)))
            .WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.ExperienceYears).InclusiveBetween(0, 60).When(x => x.ExperienceYears is not null).WithErrorCode("OUT_OF_RANGE");
    }
}

public sealed class AvailabilityUpdateValidator : AbstractValidator<AvailabilityUpdate>
{
    public AvailabilityUpdateValidator() =>
        RuleFor(x => x.Weekly).NotNull().When(x => x.FollowCompanyHours != true).WithErrorCode("REQUIRED");
}

public sealed class DayOffInputValidator : AbstractValidator<DayOffInput>
{
    public DayOffInputValidator()
    {
        RuleFor(x => x.Scope).Must(s => s is null or "Self" or "Company").WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.FromDate).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.ToDate).GreaterThanOrEqualTo(x => x.FromDate).When(x => x.ToDate is not null && x.FromDate is not null)
            .WithErrorCode("END_BEFORE_START");
        RuleFor(x => x.Note).MaximumLength(200).WithErrorCode("MAX_LENGTH");
    }
}

public sealed class DutyInputValidator : AbstractValidator<DutyInput>
{
    public DutyInputValidator() => RuleFor(x => x.IsOnDuty).NotNull().WithErrorCode("REQUIRED");
}
