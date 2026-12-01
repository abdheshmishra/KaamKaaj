using FluentValidation;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.Application.Providers.Validators;

public sealed class SubmitApplicationRequestValidator : AbstractValidator<SubmitApplicationRequest>
{
    public SubmitApplicationRequestValidator()
    {
        RuleFor(x => x.ProviderAgreementVersion).NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(20).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.ConfirmInformationTrue).Equal(true).WithErrorCode("REQUIRED");
    }
}
