using FluentValidation;
using WorkerMarketplace.Application.Identity.Contracts;

namespace WorkerMarketplace.Application.Identity.Validators;

/// <summary>Input rules for POST /auth/refresh.</summary>
public sealed class RefreshRequestValidator : AbstractValidator<RefreshRequest>
{
    public RefreshRequestValidator()
    {
        RuleFor(x => x.RefreshToken).MaximumLength(200).WithErrorCode("MAX_LENGTH");
    }
}
