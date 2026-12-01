using FluentValidation;
using WorkerMarketplace.Application.Catalog.Contracts;
using WorkerMarketplace.Core.Catalog;

namespace WorkerMarketplace.Application.Catalog.Validators;

/// <summary>Input rules for creating or editing a service.</summary>
public sealed class ServiceInputValidator : AbstractValidator<ServiceInput>
{
    public ServiceInputValidator()
    {
        RuleFor(x => x.CategoryId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.NameEn)
            .NotEmpty().WithErrorCode("REQUIRED")
            .Must(name => name is null || name.Trim().Length is >= 2 and <= 80).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.NameNe)
            .Must(name => name is null || name.Trim().Length is >= 2 and <= 80).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.DescriptionEn).MaximumLength(500).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.DescriptionNe).MaximumLength(500).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.WhatsIncludedEn).MaximumLength(1000).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.WhatsIncludedNe).MaximumLength(1000).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.BookingMode).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.PriceBasis)
            .NotNull()
            .When(x => x.BookingMode is BookingMode.FixedPrice or BookingMode.Both)
            .WithErrorCode("REQUIRED");
        RuleFor(x => x.UnitNameEn)
            .NotEmpty()
            .When(x => x.PriceBasis == PriceBasis.PerUnit)
            .WithErrorCode("REQUIRED");
        RuleFor(x => x.UnitNameEn).MaximumLength(30).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.UnitNameNe).MaximumLength(30).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.MinHours)
            .NotNull()
            .When(x => x.PriceBasis == PriceBasis.PerHour)
            .WithErrorCode("REQUIRED");
        RuleFor(x => x.MinHours)
            .Must(hours => hours is null || (hours > 0 && hours <= 24 && decimal.Round(hours.Value, 1) == hours.Value))
            .WithErrorCode("OUT_OF_RANGE");
    }
}
