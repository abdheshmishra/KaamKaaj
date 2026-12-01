using FluentValidation;
using WorkerMarketplace.Application.Companies.Contracts;
using WorkerMarketplace.Application.Identity;

namespace WorkerMarketplace.Application.Companies.Validators;

public sealed class InviteRequestValidator : AbstractValidator<InviteRequest>
{
    public InviteRequestValidator()
    {
        RuleFor(x => x.PhoneNumber).NotEmpty().WithErrorCode("REQUIRED")
            .Must(phone => phone is null || PhoneNumber.TryNormalise(phone, out _)).WithErrorCode("PHONE_INVALID");
        RuleFor(x => x.DisplayName).MaximumLength(150).WithErrorCode("MAX_LENGTH");
    }
}
