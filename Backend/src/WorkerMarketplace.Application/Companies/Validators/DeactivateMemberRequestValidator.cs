using FluentValidation;
using WorkerMarketplace.Application.Companies.Contracts;

namespace WorkerMarketplace.Application.Companies.Validators;

public sealed class DeactivateMemberRequestValidator : AbstractValidator<DeactivateMemberRequest>
{
    public DeactivateMemberRequestValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(1000).WithErrorCode("MAX_LENGTH");
    }
}
