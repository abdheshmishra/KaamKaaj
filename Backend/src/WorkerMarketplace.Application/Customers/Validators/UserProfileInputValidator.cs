using FluentValidation;
using WorkerMarketplace.Application.Customers.Contracts;

namespace WorkerMarketplace.Application.Customers.Validators;

public sealed class UserProfileInputValidator : AbstractValidator<UserProfileInput>
{
    private static readonly string[] Languages = ["en", "ne"];

    public UserProfileInputValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().WithErrorCode("REQUIRED")
            .Must(name => name is null || name.Trim().Length >= 2).WithErrorCode("MIN_LENGTH")
            .MaximumLength(150).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.Email).MaximumLength(256).WithErrorCode("MAX_LENGTH")
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email)).WithErrorCode("EMAIL_INVALID");
        RuleFor(x => x.PreferredLanguage).NotEmpty().WithErrorCode("REQUIRED")
            .Must(language => language is null || Languages.Contains(language)).WithErrorCode("INVALID_VALUE");
        RuleFor(x => x.RemovePhoto).Must(remove => remove != true).When(x => x.PhotoUploadId is not null)
            .WithErrorCode("CONFLICTING_FIELDS");
    }
}
