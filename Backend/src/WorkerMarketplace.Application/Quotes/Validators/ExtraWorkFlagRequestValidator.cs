using FluentValidation;
using WorkerMarketplace.Application.Quotes.Contracts;

namespace WorkerMarketplace.Application.Quotes.Validators;

public sealed class ExtraWorkFlagRequestValidator : AbstractValidator<ExtraWorkFlagRequest>
{
    /// <summary>Photos a member can add to one flag.</summary>
    public const int MaxPhotos = 5;

    public ExtraWorkFlagRequestValidator()
    {
        RuleFor(x => x.Note).NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(1000).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.UploadIds)
            .Must(ids => ids is null || ids.Count <= MaxPhotos).WithErrorCode("PHOTO_LIMIT_REACHED")
            .Must(ids => ids is null || ids.Distinct().Count() == ids.Count).WithErrorCode("DUPLICATE_VALUE");
    }
}
