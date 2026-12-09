using FluentValidation;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Quotes.Contracts;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Quotes.Validators;

/// <summary>
/// The shape of a quote. The service checks the rest: discount not above the subtotal, validity and the proposed time.
/// </summary>
public sealed class QuoteInputValidator : AbstractValidator<QuoteInput>
{
    public QuoteInputValidator(IOptions<QuoteOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var maxLines = options.Value.MaxLines;
        RuleFor(x => x.Items).NotEmpty().WithErrorCode("REQUIRED")
            .Must(items => items is null || items.Count <= maxLines).WithErrorCode("TOO_MANY_ITEMS");
        RuleForEach(x => x.Items).NotNull().WithErrorCode("REQUIRED").SetValidator(new QuoteLineInputValidator());
        RuleFor(x => x.Discount).GreaterThanOrEqualTo(0).WithErrorCode("INVALID_VALUE");
        RuleFor(x => x.EstimatedDuration).MaximumLength(50).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.TermsText).MaximumLength(1000).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.ProposedSlotEndUtc)
            .Must((input, end) => end is null || input.ProposedSlotStartUtc is null || end > input.ProposedSlotStartUtc)
            .WithErrorCode("INVALID_RANGE");
    }
}
