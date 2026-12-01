using FluentValidation;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.Application.Providers.Validators;

public sealed class RatesInputValidator : AbstractValidator<RatesInput>
{
    public RatesInputValidator()
    {
        RuleFor(x => x.Rates).NotNull().WithErrorCode("REQUIRED");
        RuleForEach(x => x.Rates).Must(IsValidRate).WithErrorCode("OUT_OF_RANGE");
    }

    /// <summary>A known service and a positive rate with at most two decimal places.</summary>
    private static bool IsValidRate(RateInput entry) =>
        entry.ServiceId is not null && entry.Rate is > 0 && decimal.Round(entry.Rate.Value, 2) == entry.Rate.Value;
}
