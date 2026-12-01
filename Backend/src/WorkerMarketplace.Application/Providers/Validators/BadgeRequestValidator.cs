using FluentValidation;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.Application.Providers.Validators;

public sealed class BadgeRequestValidator : AbstractValidator<BadgeRequest>
{
    public BadgeRequestValidator()
    {
        RuleFor(x => x.Badge).Equal("SkillChecked").WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.CategoryId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.CheckType).Must(type => type is "Interview" or "TradeCheck").WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.CheckedOn).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.Outcome).Must(outcome => outcome is "Passed" or "NotPassed").WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.EvidenceNote).MaximumLength(500).WithErrorCode("MAX_LENGTH");
    }
}
