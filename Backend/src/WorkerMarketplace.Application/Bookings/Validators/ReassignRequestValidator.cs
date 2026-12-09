using FluentValidation;
using WorkerMarketplace.Application.Bookings.Contracts;

namespace WorkerMarketplace.Application.Bookings.Validators;

public sealed class ReassignRequestValidator : AbstractValidator<ReassignRequest>
{
    public ReassignRequestValidator()
    {
        RuleFor(x => x.MemberUserId).NotEmpty().WithErrorCode("REQUIRED");
        RuleFor(x => x.Note).MaximumLength(500).WithErrorCode("MAX_LENGTH");
    }
}
