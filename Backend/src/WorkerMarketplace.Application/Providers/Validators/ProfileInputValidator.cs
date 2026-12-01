using FluentValidation;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.Application.Providers.Validators;

public sealed class ProfileInputValidator : AbstractValidator<ProfileInput>
{
    public ProfileInputValidator()
    {
        RuleFor(x => x.BioEn).MaximumLength(500).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.BioNe).MaximumLength(500).WithErrorCode("MAX_LENGTH");
    }
}
