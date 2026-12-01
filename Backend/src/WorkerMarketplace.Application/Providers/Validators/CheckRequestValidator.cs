using FluentValidation;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.Application.Providers.Validators;

public sealed class CheckRequestValidator : AbstractValidator<CheckRequest>
{
    public static readonly string[] Codes =
        ["doc-type-valid", "name-dob-match", "selfie-match", "age-18", "no-duplicate"];

    public CheckRequestValidator()
    {
        RuleFor(x => x.CheckCode).NotEmpty().WithErrorCode("REQUIRED")
            .Must(code => code is null || Codes.Contains(code)).WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.Passed).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.Note).MaximumLength(500).WithErrorCode("MAX_LENGTH");
    }
}
