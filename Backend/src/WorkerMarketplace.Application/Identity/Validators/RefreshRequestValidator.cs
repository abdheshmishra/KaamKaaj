using FluentValidation;

namespace WorkerMarketplace.Application.Identity;

/// <summary>Input rules for POST /auth/refresh.</summary>
public sealed class RefreshRequestValidator : AbstractValidator<RefreshRequest>
{
    public RefreshRequestValidator()
    {
        RuleFor(x => x.RefreshToken).MaximumLength(200).WithErrorCode("MAX_LENGTH");
    }
}
