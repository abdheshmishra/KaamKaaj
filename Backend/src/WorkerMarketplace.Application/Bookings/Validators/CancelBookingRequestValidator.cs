using FluentValidation;
using WorkerMarketplace.Application.Bookings.Contracts;

namespace WorkerMarketplace.Application.Bookings.Validators;

public sealed class CancelBookingRequestValidator : AbstractValidator<CancelBookingRequest>
{
    public CancelBookingRequestValidator()
    {
        RuleFor(x => x.ReasonCode).NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(50).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.Note).MaximumLength(500).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.ExpectedFee).GreaterThanOrEqualTo(0).WithErrorCode("INVALID_VALUE");
    }
}
