using FluentValidation;
using WorkerMarketplace.Application.Trust.Contracts;

namespace WorkerMarketplace.Application.Trust.Validators;

/// <summary>A type, a category, a description of 10 to 2000 characters and up to 5 photos.</summary>
public sealed class RaiseCaseRequestValidator : AbstractValidator<RaiseCaseRequest>
{
    public const int MinDescription = 10;
    public const int MaxDescription = 2000;

    public RaiseCaseRequestValidator()
    {
        RuleFor(x => x.Type).NotEmpty().WithErrorCode("REQUIRED");
        RuleFor(x => x.CategoryCode).NotEmpty().WithErrorCode("REQUIRED")
            .When(x => !string.Equals(x.Type, "NoShow", StringComparison.OrdinalIgnoreCase));
        RuleFor(x => x.Description).NotEmpty().WithErrorCode("REQUIRED")
            .Must(d => d is null || d.Trim().Length >= MinDescription).WithErrorCode("MIN_LENGTH")
            .WithMessage($"Please describe it in at least {MinDescription} characters.")
            .MaximumLength(MaxDescription).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.UploadIds).Must(ids => ids is null || ids.Count <= CaseService.MaxPhotosPerMessage)
            .WithErrorCode(CaseService.PhotoLimitReached)
            .WithMessage($"Add up to {CaseService.MaxPhotosPerMessage} photos.");
    }
}

/// <summary>Text up to 2000 characters, up to 5 photos, and at least one of the two.</summary>
public sealed class CaseMessageRequestValidator : AbstractValidator<CaseMessageRequest>
{
    public CaseMessageRequestValidator()
    {
        RuleFor(x => x.Body).MaximumLength(RaiseCaseRequestValidator.MaxDescription).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.Body).Must((x, body) => !string.IsNullOrWhiteSpace(body) || x.UploadIds is { Count: > 0 })
            .WithErrorCode("REQUIRED").WithMessage("Write a message or add a photo.");
        RuleFor(x => x.UploadIds).Must(ids => ids is null || ids.Count <= CaseService.MaxPhotosPerMessage)
            .WithErrorCode(CaseService.PhotoLimitReached)
            .WithMessage($"Add up to {CaseService.MaxPhotosPerMessage} photos.");
    }
}
