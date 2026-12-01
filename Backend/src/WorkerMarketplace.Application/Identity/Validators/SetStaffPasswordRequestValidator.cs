using FluentValidation;
using Microsoft.Extensions.Options;

namespace WorkerMarketplace.Application.Identity;

/// <summary>Input rules for setting a staff password from a link.</summary>
public sealed class SetStaffPasswordRequestValidator : AbstractValidator<SetStaffPasswordRequest>
{
    public SetStaffPasswordRequestValidator(IOptions<StaffOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        RuleFor(x => x.Token)
            .NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(100).WithErrorCode("MAX_LENGTH");

        RuleFor(x => x.NewPassword)
            .NotEmpty().WithErrorCode("PASSWORD_POLICY")
            .Must(password => password is not null
                              && password.Length >= options.Value.PasswordMinLength
                              && password.Length <= StaffOptions.PasswordMaxLength)
            .WithErrorCode("PASSWORD_POLICY");
    }
}
