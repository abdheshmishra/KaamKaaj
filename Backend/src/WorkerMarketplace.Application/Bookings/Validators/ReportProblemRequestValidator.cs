using FluentValidation;
using WorkerMarketplace.Application.Bookings.Contracts;

namespace WorkerMarketplace.Application.Bookings.Validators;

/// <summary>A reason, 10 to 2000 characters saying what went wrong, and at most 5 photos.</summary>
public sealed class ReportProblemRequestValidator : AbstractValidator<ReportProblemRequest>
{
    public const int MinDescriptionLength = 10;
    public const int MaxDescriptionLength = 2000;

    public ReportProblemRequestValidator()
    {
        RuleFor(x => x.CategoryCode).NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(50).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.Description).NotEmpty().WithErrorCode("REQUIRED")
            .Must(text => text is null || text.Trim().Length >= MinDescriptionLength).WithErrorCode("MIN_LENGTH")
            .WithMessage("Please describe the problem in at least 10 characters.")
            .MaximumLength(MaxDescriptionLength).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.UploadIds)
            .Must(ids => ids is null || ids.Count <= BookingProblemService.MaxPhotos)
            .WithErrorCode("PHOTO_LIMIT_REACHED")
            .Must(ids => ids is null || ids.Distinct().Count() == ids.Count).WithErrorCode("DUPLICATE_VALUE");
    }
}
