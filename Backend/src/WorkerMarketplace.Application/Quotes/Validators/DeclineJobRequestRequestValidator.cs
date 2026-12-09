using FluentValidation;
using WorkerMarketplace.Application.Quotes.Contracts;

namespace WorkerMarketplace.Application.Quotes.Validators;

public sealed class DeclineJobRequestRequestValidator : AbstractValidator<DeclineJobRequestRequest>
{
    public DeclineJobRequestRequestValidator()
    {
        RuleFor(x => x.ReasonCode).MaximumLength(50).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.Note).MaximumLength(500).WithErrorCode("MAX_LENGTH");
    }
}
