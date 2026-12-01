using FluentValidation;
using WorkerMarketplace.Application.Catalog.Contracts;

namespace WorkerMarketplace.Application.Catalog.Validators;

/// <summary>Input rules for creating or editing a category.</summary>
public sealed class CategoryInputValidator : AbstractValidator<CategoryInput>
{
    public CategoryInputValidator()
    {
        RuleFor(x => x.NameEn)
            .NotEmpty().WithErrorCode("REQUIRED")
            .Must(name => name is null || name.Trim().Length is >= 2 and <= 60).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.NameNe)
            .Must(name => name is null || name.Trim().Length is >= 2 and <= 60).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.DescriptionEn).MaximumLength(300).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.DescriptionNe).MaximumLength(300).WithErrorCode("MAX_LENGTH");
    }
}
