using FluentValidation;
using WorkerMarketplace.Application.Trust.Contracts;

namespace WorkerMarketplace.Application.Trust.Validators;

/// <summary>1 to 5 whole stars; the comment is optional, up to 1000 characters.</summary>
public sealed class WriteReviewRequestValidator : AbstractValidator<WriteReviewRequest>
{
    public const int MaxCommentLength = 1000;

    public WriteReviewRequestValidator()
    {
        RuleFor(x => x.Rating).NotNull().WithErrorCode("REQUIRED")
            .InclusiveBetween(1, 5).WithErrorCode("OUT_OF_RANGE").WithMessage("Choose 1 to 5 stars.");
        RuleFor(x => x.Comment).MaximumLength(MaxCommentLength).WithErrorCode("MAX_LENGTH");
    }
}
