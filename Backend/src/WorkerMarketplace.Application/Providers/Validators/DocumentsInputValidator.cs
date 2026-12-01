using FluentValidation;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.Application.Providers.Validators;

public sealed class DocumentsInputValidator : AbstractValidator<DocumentsInput>
{
    public DocumentsInputValidator()
    {
        RuleFor(x => x.IdDocumentKind).NotEmpty().WithErrorCode("REQUIRED")
            .Must(kind => kind is null or "Citizenship" or "NationalId").WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.FrontUploadId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.BackUploadId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.SelfieUploadId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.DocumentNumber).NotEmpty().WithErrorCode("REQUIRED")
            .Must(number => number is null || number.Trim().Length >= 3).WithErrorCode("MIN_LENGTH")
            .MaximumLength(50).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.IssueDistrictId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.ConsentGiven).Equal(true).WithErrorCode("REQUIRED");
    }
}
