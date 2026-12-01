using FluentValidation;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.Application.Providers.Validators;

public sealed class PersonalInputValidator : AbstractValidator<PersonalInput>
{
    public static readonly string[] Genders = ["Female", "Male", "Other", "PreferNotToSay"];

    public PersonalInputValidator()
    {
        RuleFor(x => x.LegalFullName).NotEmpty().WithErrorCode("REQUIRED")
            .Must(name => name is null || name.Trim().Length is >= 2 and <= 150).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.DateOfBirth).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.Gender).Must(gender => gender is null || Genders.Contains(gender)).WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.AddressText).NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(300).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.HomeWardId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.EmergencyContactName).NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(150).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.EmergencyContactPhone).NotEmpty().WithErrorCode("REQUIRED")
            .Must(phone => phone is null || PhoneNumber.TryNormalise(phone, out _)).WithErrorCode("PHONE_INVALID");
        RuleFor(x => x.EmergencyContactRelation).MaximumLength(50).WithErrorCode("MAX_LENGTH");
    }
}
