using FluentValidation;
using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity.Validators;

/// <summary>Input rules for POST /auth/verify-otp. The code may use ASCII or Devanagari digits.</summary>
public sealed class VerifyOtpRequestValidator : AbstractValidator<VerifyOtpRequest>
{
    public VerifyOtpRequestValidator()
    {
        RuleFor(x => x.Purpose)
            .Must(purpose => purpose is OtpPurpose.Login or OtpPurpose.StaffLogin)
            .WithErrorCode("INVALID_FORMAT");

        When(x => x.Purpose == OtpPurpose.Login, () =>
            RuleFor(x => x.Phone)
                .Must(phone => PhoneNumber.TryNormalise(phone, out _))
                .WithErrorCode("PHONE_INVALID"));

        When(x => x.Purpose == OtpPurpose.StaffLogin, () =>
            RuleFor(x => x.ChallengeId)
                .NotEmpty().WithErrorCode("REQUIRED")
                .MaximumLength(100).WithErrorCode("MAX_LENGTH"));

        RuleFor(x => x.Code)
            .NotEmpty().WithErrorCode("REQUIRED")
            .Must(IsSixDigits).WithErrorCode("INVALID_FORMAT");

        RuleFor(x => x.App).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.DeviceName).MaximumLength(100).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.Platform)
            .Must(platform => platform is null || IdentityCodes.DevicePlatforms.Contains(platform))
            .WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.DeviceId).MaximumLength(64).WithErrorCode("MAX_LENGTH");
    }

    private static bool IsSixDigits(string? code) =>
        code is not null
        && Secrets.NormaliseDigits(code) is { Length: OtpOptions.CodeLength } digits
        && digits.All(char.IsAsciiDigit);
}
