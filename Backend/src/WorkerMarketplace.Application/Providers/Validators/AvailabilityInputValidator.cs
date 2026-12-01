using FluentValidation;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.Application.Providers.Validators;

public sealed class AvailabilityInputValidator : AbstractValidator<AvailabilityInput>
{
    public AvailabilityInputValidator()
    {
        RuleFor(x => x.Weekly).NotNull().WithErrorCode("REQUIRED");
        RuleForEach(x => x.Weekly).Must(day => day.DayOfWeek is >= 0 and <= 6).WithErrorCode("OUT_OF_RANGE");
    }
}
