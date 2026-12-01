using FluentValidation;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.Application.Providers.Validators;

public sealed class ServicesUpdateValidator : AbstractValidator<ServicesUpdate>
{
    public ServicesUpdateValidator()
    {
        RuleFor(x => x.Services).NotEmpty().WithErrorCode("REQUIRED");
        RuleForEach(x => x.Services).Must(IsValidChoice).WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.ExperienceYears).InclusiveBetween(0, 60).When(x => x.ExperienceYears is not null)
            .WithErrorCode("OUT_OF_RANGE");
    }

    /// <summary>A known service; a rate, when given, is positive with at most two decimal places.</summary>
    private static bool IsValidChoice(ServiceChoice choice) =>
        choice.ServiceId is not null
        && (choice.Rate is null || (choice.Rate > 0 && decimal.Round(choice.Rate.Value, 2) == choice.Rate.Value));
}
