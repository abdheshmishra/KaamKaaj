using FluentValidation;
using WorkerMarketplace.Application.Quotes.Contracts;

namespace WorkerMarketplace.Application.Quotes.Validators;

public sealed class InspectionOfferInputValidator : AbstractValidator<InspectionOfferInput>
{
    public InspectionOfferInputValidator()
    {
        RuleFor(x => x.TermsText).NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(1000).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.ProposedSlotStartUtc).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.ProposedSlotEndUtc).NotNull().WithErrorCode("REQUIRED")
            .Must((input, end) => end is null || input.ProposedSlotStartUtc is null || end > input.ProposedSlotStartUtc)
            .WithErrorCode("INVALID_RANGE");
    }
}
