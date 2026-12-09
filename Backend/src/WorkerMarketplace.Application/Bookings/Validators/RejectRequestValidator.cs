using FluentValidation;
using WorkerMarketplace.Application.Bookings.Contracts;

namespace WorkerMarketplace.Application.Bookings.Validators;

/// <summary>Whether the reason exists, and needs a note, is checked against the reason list afterwards.</summary>
public sealed class RejectRequestValidator : AbstractValidator<RejectRequest>
{
    public RejectRequestValidator()
    {
        RuleFor(x => x.ReasonCode).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(50).WithErrorCode("MAX_LENGTH");
        RuleFor(x => x.Note).MaximumLength(500).WithErrorCode("MAX_LENGTH");
    }
}
