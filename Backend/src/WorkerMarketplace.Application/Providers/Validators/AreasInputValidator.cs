using FluentValidation;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.Application.Providers.Validators;

public sealed class AreasInputValidator : AbstractValidator<AreasInput>
{
    public AreasInputValidator() => RuleFor(x => x.WardIds).NotEmpty().WithErrorCode("REQUIRED");
}
