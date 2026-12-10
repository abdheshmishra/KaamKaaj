using FluentValidation;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Quotes.Contracts;

namespace WorkerMarketplace.Application.Quotes.Validators;

/// <summary>The same price rules as a first quote, plus the purpose; the booking already has its time.</summary>
public sealed class BookingQuoteInputValidator : AbstractValidator<BookingQuoteInput>
{
    public static readonly string[] Purposes = ["AfterInspection", "Initial", "ExtraWork"];

    public BookingQuoteInputValidator(IOptions<QuoteOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var maxLines = options.Value.MaxLines;
        RuleFor(x => x.Purpose).NotEmpty().WithErrorCode("REQUIRED")
            .Must(purpose => purpose is null || Purposes.Contains(purpose)).WithErrorCode("INVALID_VALUE");
        RuleFor(x => x.ExtraWorkFlagId).Null().When(x => x.Purpose != "ExtraWork").WithErrorCode("NOT_ALLOWED");
        RuleFor(x => x.ProposedSlotStartUtc).Null().WithErrorCode("NOT_ALLOWED");
        RuleFor(x => x.ProposedSlotEndUtc).Null().WithErrorCode("NOT_ALLOWED");
        RuleFor(x => x.Items).NotEmpty().WithErrorCode("REQUIRED")
            .Must(items => items is null || items.Count <= maxLines).WithErrorCode("TOO_MANY_ITEMS");
        RuleForEach(x => x.Items).NotNull().WithErrorCode("REQUIRED").SetValidator(new QuoteLineInputValidator());
        RuleFor(x => x.Discount).GreaterThanOrEqualTo(0).WithErrorCode("INVALID_VALUE");
        RuleFor(x => x.EstimatedDuration).MaximumLength(50).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.TermsText).MaximumLength(1000).WithErrorCode("MAX_LENGTH");
    }
}
