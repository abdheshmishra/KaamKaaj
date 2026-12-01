using FluentValidation;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

// Input rules (API_AUTH_CATALOG_PROVIDERS §1). Error codes are the field codes from §0.6.
// Only the Login purpose is available in this step; AccountDeletion and StaffLogin arrive with their features.

public sealed class SendOtpRequestValidator : AbstractValidator<SendOtpRequest>
{
    public SendOtpRequestValidator()
    {
        RuleFor(x => x.Purpose).Equal(OtpPurpose.Login).WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.Phone).Must(p => PhoneNumber.TryNormalise(p, out _)).WithErrorCode("PHONE_INVALID");
        RuleFor(x => x.DeviceId).MaximumLength(64).WithErrorCode("MAX_LENGTH");
    }
}

public sealed class VerifyOtpRequestValidator : AbstractValidator<VerifyOtpRequest>
{
    public VerifyOtpRequestValidator()
    {
        RuleFor(x => x.Purpose).Equal(OtpPurpose.Login).WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.Phone).Must(p => PhoneNumber.TryNormalise(p, out _)).WithErrorCode("PHONE_INVALID");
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
