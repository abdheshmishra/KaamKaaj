using FluentValidation;
using WorkerMarketplace.Application.Quotes.Contracts;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Quotes.Validators;

public sealed class QuoteLineInputValidator : AbstractValidator<QuoteLineInput>
{
    public QuoteLineInputValidator()
    {
        RuleFor(x => x.ItemType).NotEmpty().WithErrorCode("REQUIRED")
            .Must(type => type is null || Enum.TryParse<QuoteItemType>(type, ignoreCase: false, out _))
            .WithErrorCode("INVALID_VALUE");
        RuleFor(x => x.Description).NotEmpty().WithErrorCode("REQUIRED")
            .Must(text => text is null || text.Trim().Length >= 2).WithErrorCode("MIN_LENGTH")
            .MaximumLength(200).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.Quantity).NotNull().WithErrorCode("REQUIRED")
            .GreaterThan(0).WithErrorCode("INVALID_VALUE")
            .LessThan(100_000_000).WithErrorCode("INVALID_VALUE");
        RuleFor(x => x.Unit).MaximumLength(30).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.UnitPrice).NotNull().WithErrorCode("REQUIRED")
            .GreaterThanOrEqualTo(0).WithErrorCode("INVALID_VALUE")
            .LessThan(10_000_000).WithErrorCode("INVALID_VALUE");
    }
}
