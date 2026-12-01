using FluentValidation;
using WorkerMarketplace.Application.Providers.Contracts;

namespace WorkerMarketplace.Application.Providers.Validators;

public sealed class AvailabilityUpdateValidator : AbstractValidator<AvailabilityUpdate>
{
    public AvailabilityUpdateValidator() =>
        RuleFor(x => x.Weekly).NotNull().When(x => x.FollowCompanyHours != true).WithErrorCode("REQUIRED");
}
