using FluentValidation;
using WorkerMarketplace.Application.Quotes.Contracts;

namespace WorkerMarketplace.Application.Quotes.Validators;

public sealed class RejectQuoteRequestValidator : AbstractValidator<RejectQuoteRequest>
{
    public RejectQuoteRequestValidator()
    {
        RuleFor(x => x.ReasonCode).MaximumLength(50).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.Note).MaximumLength(500).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.Outcome)
            .Must(outcome => outcome is null or QuoteDecisionService.EndJob or QuoteDecisionService.AskNewPrice)
            .WithErrorCode("INVALID_VALUE");
    }
}
