using System.Text.Json.Serialization;
using FluentValidation;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Core.Catalog;

namespace WorkerMarketplace.Application.Catalog;

// Request/response shapes for /admin/catalog, /admin/pricing-rules and /admin/commission-rules
// (API_PAYMENTS_ADMIN_SUPPORT §6).

public sealed record CategoryInput(string? NameEn, string? NameNe, string? DescriptionEn, string? DescriptionNe, Guid? IconUploadId);

public sealed record AdminCategory(Guid CategoryPublicId, string NameEn, string? NameNe, string? DescriptionEn,
    string? DescriptionNe, Guid? IconFileId, int SortOrder, bool IsActive, int ServicesActive, int ServicesTotal,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? CommissionPercent, string Etag)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Warnings { get; init; }
}

public sealed record AdminCategoryList(IReadOnlyList<AdminCategory> Items, string ListEtag);

public sealed record ReorderRequest(IReadOnlyList<Guid>? OrderedIds);

public sealed record ServiceReorderRequest(Guid? CategoryId, IReadOnlyList<Guid>? OrderedIds);

public sealed record StateChangeRequest(ReasonBlock? Reason);

public sealed record DrillDown(string Resource, string Query);

public sealed record StateResult(bool IsActive)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? CategoryPublicId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ActiveBookingsContinuing { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DrillDown? BookingsDrillDown { get; init; }
}

public sealed record ServiceInput(Guid? CategoryId, string? NameEn, string? NameNe, string? DescriptionEn, string? DescriptionNe,
    string? WhatsIncludedEn, string? WhatsIncludedNe, BookingMode? BookingMode, PriceBasis? PriceBasis,
    string? UnitNameEn, string? UnitNameNe, decimal? MinHours);

public sealed record AdminServiceItem(Guid ServicePublicId, Guid CategoryPublicId, string NameEn, string? NameNe,
    BookingMode BookingMode, PriceBasis? PriceBasis, decimal? MinPrice, decimal? MaxPrice, decimal? VisitFee, bool IsActive,
    IReadOnlyList<string> ActivationBlockedBy, int SortOrder, string Etag);

public sealed record AdminServiceList(IReadOnlyList<AdminServiceItem> Items);

public sealed record AdminServiceDetail(Guid ServicePublicId, Guid CategoryPublicId, string NameEn, string? NameNe,
    string? DescriptionEn, string? DescriptionNe, string? WhatsIncludedEn, string? WhatsIncludedNe, BookingMode BookingMode,
    PriceBasis? PriceBasis, string? UnitNameEn, string? UnitNameNe, decimal? MinHours, decimal? MinPrice, decimal? MaxPrice,
    decimal? VisitFee, decimal? InspectionFee, string? FeeDisclosureEn, string? FeeDisclosureNe, short DefaultDurationMinutes,
    short MaxQuantity, bool IsActive, IReadOnlyList<string> ActivationBlockedBy, int SortOrder, string Etag);

// ---------- pricing and commission ----------

public sealed record ChangedBy(string? By, DateTime AtUtc);

public sealed record PricingRule(Guid ServicePublicId, string Service, string Category, BookingMode BookingMode,
    PriceBasis? PriceBasis, decimal? MinPrice, decimal? MaxPrice, decimal? VisitFee, decimal? InspectionFee,
    string? FeeDisclosureEn, string? FeeDisclosureNe, int ProvidersWithRates, int InactiveRates, ChangedBy? LastChanged, string Etag);

public sealed record PricingRuleList(IReadOnlyList<PricingRule> Items, string FeeAmountsNote);

public sealed record PricePreviewRequest(decimal? MinPrice, decimal? MaxPrice);

public sealed record AffectedProvider(Guid ProviderPublicId, string DisplayName, decimal Rate);

public sealed record PricePreview(int AffectedProviderCount, IReadOnlyList<AffectedProvider> AffectedProviders,
    bool ExistingBookingsKeepPrice);

public sealed record PricingUpdateRequest(decimal? MinPrice, decimal? MaxPrice, decimal? VisitFee, decimal? InspectionFee,
    string? FeeDisclosureEn, string? FeeDisclosureNe, int? ExpectedAffectedProviderCount, ReasonBlock? Reason);

public sealed record PricingUpdateResult(Guid ServicePublicId, decimal? MinPrice, decimal? MaxPrice, int RatesMadeInactive, string Etag);

public sealed record CommissionItem(Guid CategoryPublicId, string Category, decimal? CommissionPercent,
    DateTime? EffectiveFromUtc, string? ChangedBy, string? Etag);

public sealed record CommissionList(IReadOnlyList<CommissionItem> Items);

public sealed record CommissionChangeRequest(Guid? CategoryId, decimal? CommissionPercent, ReasonBlock? Reason);

public sealed record CommissionChangeResult(Guid CategoryPublicId, decimal CommissionPercent, DateTime EffectiveFromUtc,
    decimal? PreviousPercent);

public sealed record CommissionVersion(decimal CommissionPercent, DateTime EffectiveFromUtc, DateTime? EffectiveToUtc, string? CreatedBy);

public sealed record CommissionHistory(IReadOnlyList<CommissionVersion> Items);

// ---------- input rules ----------

internal static class Rules
{
    public static bool Money(decimal? v) => v is null || (v >= 0 && decimal.Round(v.Value, 2) == v.Value && v <= 99_999_999m);

    public static void Reason<T>(AbstractValidator<T> v, System.Linq.Expressions.Expression<Func<T, ReasonBlock?>> reason)
    {
        v.RuleFor(reason).NotNull().WithErrorCode("REQUIRED");
        v.RuleFor(reason).Must(r => r?.Text is { } t && t.Trim().Length is >= 10 and <= 1000)
            .WithErrorCode("REQUIRED").OverridePropertyName("reason.text");
    }
}

public sealed class CategoryInputValidator : AbstractValidator<CategoryInput>
{
    public CategoryInputValidator()
    {
        RuleFor(x => x.NameEn).NotEmpty().WithErrorCode("REQUIRED")
            .Must(n => n is null || n.Trim().Length is >= 2 and <= 60).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.NameNe).Must(n => n is null || n.Trim().Length is >= 2 and <= 60).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.DescriptionEn).MaximumLength(300).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.DescriptionNe).MaximumLength(300).WithErrorCode("MAX_LENGTH");
        // Icons are attached once uploads exist (Phase 3 step 2).
        RuleFor(x => x.IconUploadId).Null().WithErrorCode("UPLOAD_INVALID");
    }
}

public sealed class ServiceInputValidator : AbstractValidator<ServiceInput>
{
    public ServiceInputValidator()
    {
        RuleFor(x => x.CategoryId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.NameEn).NotEmpty().WithErrorCode("REQUIRED")
            .Must(n => n is null || n.Trim().Length is >= 2 and <= 80).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.NameNe).Must(n => n is null || n.Trim().Length is >= 2 and <= 80).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.DescriptionEn).MaximumLength(500).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.DescriptionNe).MaximumLength(500).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.WhatsIncludedEn).MaximumLength(1000).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.WhatsIncludedNe).MaximumLength(1000).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.BookingMode).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.PriceBasis).NotNull().When(x => x.BookingMode is BookingMode.FixedPrice or BookingMode.Both)
            .WithErrorCode("REQUIRED");
        RuleFor(x => x.UnitNameEn).NotEmpty().When(x => x.PriceBasis == PriceBasis.PerUnit).WithErrorCode("REQUIRED");
        RuleFor(x => x.UnitNameEn).MaximumLength(30).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.UnitNameNe).MaximumLength(30).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.MinHours).NotNull().When(x => x.PriceBasis == PriceBasis.PerHour).WithErrorCode("REQUIRED");
        RuleFor(x => x.MinHours).Must(h => h is null || (h > 0 && h <= 24 && decimal.Round(h.Value, 1) == h.Value))
            .WithErrorCode("OUT_OF_RANGE");
    }
}

public sealed class ReorderRequestValidator : AbstractValidator<ReorderRequest>
{
    public ReorderRequestValidator() => RuleFor(x => x.OrderedIds).NotEmpty().WithErrorCode("REQUIRED");
}

public sealed class ServiceReorderRequestValidator : AbstractValidator<ServiceReorderRequest>
{
    public ServiceReorderRequestValidator()
    {
        RuleFor(x => x.CategoryId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.OrderedIds).NotEmpty().WithErrorCode("REQUIRED");
    }
}

public sealed class StateChangeRequestValidator : AbstractValidator<StateChangeRequest>
{
    public StateChangeRequestValidator() => Rules.Reason(this, x => x.Reason);
}

public sealed class PricePreviewRequestValidator : AbstractValidator<PricePreviewRequest>
{
    public PricePreviewRequestValidator()
    {
        RuleFor(x => x.MinPrice).NotNull().WithErrorCode("REQUIRED").Must(Rules.Money).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.MaxPrice).NotNull().WithErrorCode("REQUIRED").Must(Rules.Money).WithErrorCode("OUT_OF_RANGE")
            .GreaterThan(0).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x).Must(x => x.MinPrice is null || x.MaxPrice is null || x.MinPrice <= x.MaxPrice)
            .WithErrorCode("OUT_OF_RANGE").OverridePropertyName("minPrice");
    }
}

public sealed class PricingUpdateRequestValidator : AbstractValidator<PricingUpdateRequest>
{
    public PricingUpdateRequestValidator()
    {
        RuleFor(x => x.MinPrice).Must(Rules.Money).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.MaxPrice).Must(Rules.Money).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.MaxPrice).GreaterThan(0).When(x => x.MaxPrice is not null).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x).Must(x => (x.MinPrice is null) == (x.MaxPrice is null))
            .WithErrorCode("REQUIRED").OverridePropertyName("maxPrice");
        RuleFor(x => x).Must(x => x.MinPrice is null || x.MaxPrice is null || x.MinPrice <= x.MaxPrice)
            .WithErrorCode("OUT_OF_RANGE").OverridePropertyName("minPrice");
        RuleFor(x => x.VisitFee).Must(Rules.Money).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.InspectionFee).Must(Rules.Money).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.FeeDisclosureEn).MaximumLength(500).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.FeeDisclosureNe).MaximumLength(500).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.ExpectedAffectedProviderCount).NotNull().WithErrorCode("REQUIRED")
            .GreaterThanOrEqualTo(0).WithErrorCode("OUT_OF_RANGE");
        Rules.Reason(this, x => x.Reason);
    }
}

public sealed class CommissionChangeRequestValidator : AbstractValidator<CommissionChangeRequest>
{
    public CommissionChangeRequestValidator()
    {
        RuleFor(x => x.CategoryId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.CommissionPercent).NotNull().WithErrorCode("REQUIRED")
            .Must(p => p is null || (p >= 0 && p <= 100 && decimal.Round(p.Value, 2) == p.Value)).WithErrorCode("OUT_OF_RANGE");
        Rules.Reason(this, x => x.Reason);
    }
}
