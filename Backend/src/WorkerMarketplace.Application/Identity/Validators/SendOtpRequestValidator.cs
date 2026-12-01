using FluentValidation;
using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity.Validators;

/// <summary>
/// Input rules for POST /auth/send-otp. Purposes available now: Login (by phone) and StaffLogin (by challenge).
/// </summary>
public sealed class SendOtpRequestValidator : AbstractValidator<SendOtpRequest>
{
    public SendOtpRequestValidator()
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

        RuleFor(x => x.DeviceId).MaximumLength(64).WithErrorCode("MAX_LENGTH");
    }
}
