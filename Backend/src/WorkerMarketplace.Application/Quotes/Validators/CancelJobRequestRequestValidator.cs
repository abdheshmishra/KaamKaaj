using FluentValidation;
using WorkerMarketplace.Application.Quotes.Contracts;

namespace WorkerMarketplace.Application.Quotes.Validators;

public sealed class CancelJobRequestRequestValidator : AbstractValidator<CancelJobRequestRequest>
{
    public CancelJobRequestRequestValidator()
    {
        RuleFor(x => x.Note).MaximumLength(500).WithErrorCode("MAX_LENGTH");
    }
}
