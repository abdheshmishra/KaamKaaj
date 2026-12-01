using FluentValidation;
using WorkerMarketplace.Application.Identity.Contracts;

namespace WorkerMarketplace.Application.Identity.Validators;

/// <summary>Input rules for staff sign-in step 1.</summary>
public sealed class StaffLoginRequestValidator : AbstractValidator<StaffLoginRequest>
{
    public StaffLoginRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(256).WithErrorCode("MAX_LENGTH")
            .EmailAddress().WithErrorCode("EMAIL_INVALID");

        RuleFor(x => x.Password)
            .NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(StaffOptions.PasswordMaxLength).WithErrorCode("MAX_LENGTH");
    }
}
