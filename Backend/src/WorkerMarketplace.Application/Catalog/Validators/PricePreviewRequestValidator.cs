using FluentValidation;

namespace WorkerMarketplace.Application.Catalog;

/// <summary>Input rules for previewing a new price range.</summary>
public sealed class PricePreviewRequestValidator : AbstractValidator<PricePreviewRequest>
{
    public PricePreviewRequestValidator()
    {
        RuleFor(x => x.MinPrice)
            .NotNull().WithErrorCode("REQUIRED")
            .Must(CatalogInputRules.IsMoney).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.MaxPrice)
            .NotNull().WithErrorCode("REQUIRED")
            .Must(CatalogInputRules.IsMoney).WithErrorCode("OUT_OF_RANGE")
            .GreaterThan(0).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x)
            .Must(x => x.MinPrice is null || x.MaxPrice is null || x.MinPrice <= x.MaxPrice)
            .WithErrorCode("OUT_OF_RANGE")
            .OverridePropertyName("minPrice");
    }
}
