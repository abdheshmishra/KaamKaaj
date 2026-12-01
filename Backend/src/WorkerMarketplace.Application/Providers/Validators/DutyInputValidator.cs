using FluentValidation;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.Application.Providers.Validators;

public sealed class DutyInputValidator : AbstractValidator<DutyInput>
{
    public DutyInputValidator() => RuleFor(x => x.IsOnDuty).NotNull().WithErrorCode("REQUIRED");
}
