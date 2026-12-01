using FluentValidation;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.Application.Providers.Validators;

public sealed class StartApplicationRequestValidator : AbstractValidator<StartApplicationRequest>
{
    public StartApplicationRequestValidator() => RuleFor(x => x.Type).NotNull().WithErrorCode("REQUIRED");
}
