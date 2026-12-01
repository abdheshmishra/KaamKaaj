using FluentValidation;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.Application.Providers.Validators;

public sealed class CompanyInputValidator : AbstractValidator<CompanyInput>
{
    public CompanyInputValidator()
    {
        RuleFor(x => x.LegalName).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(200).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.TradeName).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(150).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.RegistrationNo).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(50).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.PanVatNo).NotEmpty().WithErrorCode("REQUIRED")
            .Matches("^[0-9]{9}$").WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.OfficeAddressText).NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(300).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.OfficeWardId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.ContactPhone).NotEmpty().WithErrorCode("REQUIRED")
            .Must(phone => phone is null || PhoneNumber.TryNormalise(phone, out _)).WithErrorCode("PHONE_INVALID");
        RuleFor(x => x.Email).MaximumLength(256).WithErrorCode("MAX_LENGTH")
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email)).WithErrorCode("EMAIL_INVALID");
        RuleFor(x => x.RepresentativeTitle).NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(100).WithErrorCode("MAX_LENGTH");
    }
}
