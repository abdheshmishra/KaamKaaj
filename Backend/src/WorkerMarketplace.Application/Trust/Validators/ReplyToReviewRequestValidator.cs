using FluentValidation;
using WorkerMarketplace.Application.Trust.Contracts;

namespace WorkerMarketplace.Application.Trust.Validators;

/// <summary>A reply is 2 to 500 characters, not counting spaces at either end.</summary>
public sealed class ReplyToReviewRequestValidator : AbstractValidator<ReplyToReviewRequest>
{
    public const int MinLength = 2;
    public const int MaxLength = 500;

    public ReplyToReviewRequestValidator()
    {
        RuleFor(x => x.Body).Must(body => !string.IsNullOrWhiteSpace(body)).WithErrorCode("REQUIRED")
            .WithMessage("Write your reply.");
        RuleFor(x => x.Body!.Trim()).Length(MinLength, MaxLength).WithErrorCode("LENGTH")
            .WithMessage($"Write {MinLength} to {MaxLength} characters.")
            .OverridePropertyName(nameof(ReplyToReviewRequest.Body))
            .When(x => !string.IsNullOrWhiteSpace(x.Body));
    }
}
