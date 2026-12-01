using FluentValidation;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.Application.Providers.Validators;

public sealed class KycSearchRequestValidator : AbstractValidator<KycSearchRequest>
{
    public KycSearchRequestValidator()
    {
        RuleFor(x => x.Q).NotEmpty().WithErrorCode("REQUIRED")
            .Must(text => text is null || text.Trim().Length is >= 2 and <= 100).WithErrorCode("MIN_LENGTH");
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1).When(x => x.Page is not null).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100).When(x => x.PageSize is not null).WithErrorCode("OUT_OF_RANGE");
    }
}
