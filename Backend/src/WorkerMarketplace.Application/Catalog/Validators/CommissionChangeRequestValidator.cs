using FluentValidation;
using WorkerMarketplace.Application.Catalog.Contracts;

namespace WorkerMarketplace.Application.Catalog.Validators;

/// <summary>Input rules for a commission change: 0 to 100 percent with at most two decimals.</summary>
public sealed class CommissionChangeRequestValidator : AbstractValidator<CommissionChangeRequest>
{
    public CommissionChangeRequestValidator()
    {
        RuleFor(x => x.CategoryId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.CommissionPercent)
            .NotNull().WithErrorCode("REQUIRED")
            .Must(percent => percent is null
                             || (percent >= 0 && percent <= 100 && decimal.Round(percent.Value, 2) == percent.Value))
            .WithErrorCode("OUT_OF_RANGE");
        CatalogInputRules.RequireReason(this, x => x.Reason);
    }
}
