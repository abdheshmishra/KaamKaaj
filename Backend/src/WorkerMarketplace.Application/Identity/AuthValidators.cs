using FluentValidation;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

// Input rules (API_AUTH_CATALOG_PROVIDERS §1). Error codes are the field codes from §0.6.
// Purposes available now: Login (phone) and StaffLogin (challenge). AccountDeletion arrives with account deletion.

public sealed class SendOtpRequestValidator : AbstractValidator<SendOtpRequest>
{
    public SendOtpRequestValidator()
    {
        RuleFor(x => x.Purpose).Must(p => p is OtpPurpose.Login or OtpPurpose.StaffLogin).WithErrorCode("INVALID_FORMAT");
        When(x => x.Purpose == OtpPurpose.Login, () =>
            RuleFor(x => x.Phone).Must(p => PhoneNumber.TryNormalise(p, out _)).WithErrorCode("PHONE_INVALID"));
        When(x => x.Purpose == OtpPurpose.StaffLogin, () =>
            RuleFor(x => x.ChallengeId).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(100).WithErrorCode("MAX_LENGTH"));
        RuleFor(x => x.DeviceId).MaximumLength(64).WithErrorCode("MAX_LENGTH");
    }
}

public sealed class VerifyOtpRequestValidator : AbstractValidator<VerifyOtpRequest>
{
    public VerifyOtpRequestValidator()
    {
        RuleFor(x => x.Purpose).Must(p => p is OtpPurpose.Login or OtpPurpose.StaffLogin).WithErrorCode("INVALID_FORMAT");
        When(x => x.Purpose == OtpPurpose.Login, () =>
            RuleFor(x => x.Phone).Must(p => PhoneNumber.TryNormalise(p, out _)).WithErrorCode("PHONE_INVALID"));
        When(x => x.Purpose == OtpPurpose.StaffLogin, () =>
            RuleFor(x => x.ChallengeId).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(100).WithErrorCode("MAX_LENGTH"));
        RuleFor(x => x.Code).NotEmpty().WithErrorCode("REQUIRED")
            .Must(c => c is not null && Secrets.NormaliseDigits(c) is { Length: OtpOptions.CodeLength } d && d.All(char.IsAsciiDigit))
            .WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.App).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.DeviceName).MaximumLength(100).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.Platform).Must(p => p is null || IdentityCodes.DevicePlatforms.Contains(p))
            .WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.DeviceId).MaximumLength(64).WithErrorCode("MAX_LENGTH");
    }
}

public sealed class RefreshRequestValidator : AbstractValidator<RefreshRequest>
{
    public RefreshRequestValidator() =>
        RuleFor(x => x.RefreshToken).MaximumLength(200).WithErrorCode("MAX_LENGTH");
}

public sealed class StaffLoginRequestValidator : AbstractValidator<StaffLoginRequest>
{
    public StaffLoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(256).WithErrorCode("MAX_LENGTH")
            .EmailAddress().WithErrorCode("EMAIL_INVALID");
        RuleFor(x => x.Password).NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(StaffOptions.PasswordMaxLength).WithErrorCode("MAX_LENGTH");
    }
}

public sealed class SetStaffPasswordRequestValidator : AbstractValidator<SetStaffPasswordRequest>
{
    public SetStaffPasswordRequestValidator(IOptions<StaffOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        RuleFor(x => x.Token).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(100).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.NewPassword).NotEmpty().WithErrorCode("PASSWORD_POLICY")
            .Must(p => p is not null && p.Length >= options.Value.PasswordMinLength && p.Length <= StaffOptions.PasswordMaxLength)
            .WithErrorCode("PASSWORD_POLICY");
    }
}

public sealed class SwitchRoleRequestValidator : AbstractValidator<SwitchRoleRequest>
{
    public SwitchRoleRequestValidator() => RuleFor(x => x.Role).NotNull().WithErrorCode("REQUIRED");
}
