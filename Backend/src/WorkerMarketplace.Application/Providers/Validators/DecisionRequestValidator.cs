using FluentValidation;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.Application.Providers.Validators;

public sealed class DecisionRequestValidator : AbstractValidator<DecisionRequest>
{
    public DecisionRequestValidator()
    {
        RuleFor(x => x.Reason).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.Reason).Must(reason => reason?.Text is { } text && text.Trim().Length is >= 10 and <= 1000)
            .WithErrorCode("REQUIRED").OverridePropertyName("reason.text");
        RuleFor(x => x.Reason!.Code).MaximumLength(50).When(x => x.Reason is not null).WithErrorCode("MAX_LENGTH");
    }
}
