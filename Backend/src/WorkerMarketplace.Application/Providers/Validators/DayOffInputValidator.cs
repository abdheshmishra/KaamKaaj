using FluentValidation;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.Application.Providers.Validators;

public sealed class DayOffInputValidator : AbstractValidator<DayOffInput>
{
    public DayOffInputValidator()
    {
        RuleFor(x => x.Scope).Must(scope => scope is null or "Self" or "Company").WithErrorCode("INVALID_FORMAT");
        RuleFor(x => x.FromDate).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.ToDate).GreaterThanOrEqualTo(x => x.FromDate)
            .When(x => x.ToDate is not null && x.FromDate is not null)
            .WithErrorCode("END_BEFORE_START");
        RuleFor(x => x.Note).MaximumLength(200).WithErrorCode("MAX_LENGTH");
    }
}
