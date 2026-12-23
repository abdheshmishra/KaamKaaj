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

/// <summary>
/// A payout account (PUT /provider/payout-account). Bank transfer only until the wallet choice is made (OD-03b);
/// the account number is digits only, 6–20 long, until a per-bank list exists (KI-040).
/// </summary>
public sealed class PayoutAccountInputValidator : AbstractValidator<PayoutAccountInput>
{
    public PayoutAccountInputValidator()
    {
        RuleFor(x => x.Method).NotEmpty().WithErrorCode("REQUIRED")
            .Must(m => string.Equals(m, "BankTransfer", StringComparison.OrdinalIgnoreCase))
            .WithErrorCode("INVALID_VALUE").WithMessage("Only BankTransfer can be used for now.");
        RuleFor(x => x.AccountHolderName).NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(150).WithErrorCode("TOO_LONG");
        RuleFor(x => x.BankOrWalletName).NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(100).WithErrorCode("TOO_LONG");
        RuleFor(x => x.BranchName).MaximumLength(100).WithErrorCode("TOO_LONG");
        RuleFor(x => x.AccountNumber).NotEmpty().WithErrorCode("REQUIRED")
            .Matches("^\\s*[0-9]{6,20}\\s*$").WithErrorCode("INVALID_FORMAT")
            .WithMessage("Use the account number's digits only (6 to 20).");
    }
}
