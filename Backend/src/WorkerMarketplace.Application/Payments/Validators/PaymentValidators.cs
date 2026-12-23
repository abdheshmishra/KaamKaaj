using FluentValidation;
using WorkerMarketplace.Application.Payments.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Payments;

namespace WorkerMarketplace.Application.Payments.Validators;

public sealed class CashAmountInputValidator : AbstractValidator<CashAmountInput>
{
    public CashAmountInputValidator()
    {
        RuleFor(x => x.Purpose).NotEmpty().WithErrorCode("REQUIRED")
            .Must(purpose => purpose is null || Enum.TryParse<PaymentPurpose>(purpose, ignoreCase: false, out _))
            .WithErrorCode("INVALID_VALUE").WithMessage("Choose BookingPayment, CancellationFee or InspectionFee.");
        RuleFor(x => x.Amount).NotNull().WithErrorCode("REQUIRED")
            .GreaterThan(0).WithErrorCode("OUT_OF_RANGE").WithMessage("The amount must be more than 0.")
            .LessThanOrEqualTo(10_000_000).WithErrorCode("OUT_OF_RANGE").WithMessage("The amount is too large.")
            .Must(amount => amount is null || decimal.Round(amount.Value, 2) == amount.Value)
            .WithErrorCode("INVALID_VALUE").WithMessage("Use at most 2 decimal places.");
    }
}

public sealed class PaymentMethodInputValidator : AbstractValidator<PaymentMethodInput>
{
    public PaymentMethodInputValidator()
    {
        RuleFor(x => x.Method).NotEmpty().WithErrorCode("REQUIRED")
            .Must(method => method is null || Enum.TryParse<PaymentMethod>(method, ignoreCase: false, out _))
            .WithErrorCode("INVALID_VALUE").WithMessage("Choose Cash or Online.");
    }
}

public sealed class InitiatePaymentInputValidator : AbstractValidator<InitiatePaymentInput>
{
    public InitiatePaymentInputValidator()
    {
        RuleFor(x => x.BookingId).NotEmpty().WithErrorCode("REQUIRED");
        RuleFor(x => x.Purpose).NotEmpty().WithErrorCode("REQUIRED")
            .Must(purpose => purpose is null || Enum.TryParse<PaymentPurpose>(purpose, ignoreCase: false, out _))
            .WithErrorCode("INVALID_VALUE").WithMessage("Choose BookingPayment, CancellationFee or InspectionFee.");
        RuleFor(x => x.ReturnUrl).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(500).WithErrorCode("TOO_LONG");
    }
}

public sealed class VerifyPaymentInputValidator : AbstractValidator<VerifyPaymentInput>
{
    public VerifyPaymentInputValidator()
    {
        RuleFor(x => x.AttemptId).NotEmpty().WithErrorCode("REQUIRED");
    }
}
