using FluentValidation;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.Application.Providers.Validators;

public sealed class RevokeBadgeRequestValidator : AbstractValidator<RevokeBadgeRequest>
{
    public RevokeBadgeRequestValidator() =>
        RuleFor(x => x.Reason).Must(reason => reason?.Text is { } text && text.Trim().Length is >= 10 and <= 1000)
            .WithErrorCode("REQUIRED").OverridePropertyName("reason.text");
}
