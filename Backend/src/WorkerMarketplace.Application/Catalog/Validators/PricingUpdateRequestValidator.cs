using FluentValidation;
using WorkerMarketplace.Application.Catalog.Contracts;

namespace WorkerMarketplace.Application.Catalog.Validators;

/// <summary>Input rules for changing a service's price range and fees.</summary>
public sealed class PricingUpdateRequestValidator : AbstractValidator<PricingUpdateRequest>
{
    public PricingUpdateRequestValidator()
    {
        RuleFor(x => x.MinPrice).Must(CatalogInputRules.IsMoney).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.MaxPrice).Must(CatalogInputRules.IsMoney).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.MaxPrice).GreaterThan(0).When(x => x.MaxPrice is not null).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x)
            .Must(x => (x.MinPrice is null) == (x.MaxPrice is null))
            .WithErrorCode("REQUIRED")
            .OverridePropertyName("maxPrice");
        RuleFor(x => x)
            .Must(x => x.MinPrice is null || x.MaxPrice is null || x.MinPrice <= x.MaxPrice)
            .WithErrorCode("OUT_OF_RANGE")
            .OverridePropertyName("minPrice");
        RuleFor(x => x.VisitFee).Must(CatalogInputRules.IsMoney).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.InspectionFee).Must(CatalogInputRules.IsMoney).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.FeeDisclosureEn).MaximumLength(500).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.FeeDisclosureNe).MaximumLength(500).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.ExpectedAffectedProviderCount)
            .NotNull().WithErrorCode("REQUIRED")
            .GreaterThanOrEqualTo(0).WithErrorCode("OUT_OF_RANGE");
        CatalogInputRules.RequireReason(this, x => x.Reason);
    }
}
