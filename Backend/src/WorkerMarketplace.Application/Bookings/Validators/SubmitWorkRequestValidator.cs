using FluentValidation;
using WorkerMarketplace.Application.Bookings.Contracts;

namespace WorkerMarketplace.Application.Bookings.Validators;

/// <summary>At least one photo or a short note (10 characters or more); at most 10 photos.</summary>
public sealed class SubmitWorkRequestValidator : AbstractValidator<SubmitWorkRequest>
{
    public const int MinNoteLength = 10;
    public const int MaxNoteLength = 500;

    public SubmitWorkRequestValidator()
    {
        RuleFor(x => x.PhotoUploadIds)
            .Must(ids => ids is null || ids.Count <= BookingWorkService.MaxWorkPhotos)
            .WithErrorCode("PHOTO_LIMIT_REACHED")
            .Must(ids => ids is null || ids.Distinct().Count() == ids.Count).WithErrorCode("DUPLICATE_VALUE");
        RuleFor(x => x.Notes).MaximumLength(MaxNoteLength).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.Notes)
            .Must((request, notes) => request.PhotoUploadIds is { Count: > 0 }
                                      || (notes?.Trim().Length ?? 0) >= MinNoteLength)
            .WithErrorCode("EVIDENCE_REQUIRED")
            .WithMessage("Add at least one photo or a note of 10 characters or more.");
    }
}
