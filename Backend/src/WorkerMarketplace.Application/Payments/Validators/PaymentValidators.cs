using FluentValidation;
using WorkerMarketplace.Application.Catalog.Validators;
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

/// <summary>Approve or decline a refund: a reason of 10–1,000 characters.</summary>
public sealed class RefundDecisionInputValidator : AbstractValidator<RefundDecisionInput>
{
    public RefundDecisionInputValidator() => CatalogInputRules.RequireReason(this, x => x.Reason);
}

/// <summary>A manual refund transfer: bank or wallet, a reference (no account numbers), the date, the amount.</summary>
public sealed class ManualRefundInputValidator : AbstractValidator<ManualRefundInput>
{
    public ManualRefundInputValidator()
    {
        RuleFor(x => x.TransferType).NotEmpty().WithErrorCode("REQUIRED")
            .Must(t => t is "Bank" or "Wallet").WithErrorCode("INVALID_VALUE").WithMessage("Choose Bank or Wallet.");
        RuleFor(x => x.TransferReference).NotEmpty().WithErrorCode("REQUIRED")
            .MaximumLength(100).WithErrorCode("TOO_LONG");
        RuleFor(x => x.TransferDate).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.Amount).NotNull().WithErrorCode("REQUIRED")
            .Must(a => a > 0 && CatalogInputRules.IsMoney(a)).WithErrorCode("OUT_OF_RANGE");
        CatalogInputRules.RequireReason(this, x => x.Reason);
    }
}

/// <summary>Resolving a payment exception or cash mismatch.</summary>
public sealed class ResolveExceptionInputValidator : AbstractValidator<ResolveExceptionInput>
{
    public ResolveExceptionInputValidator()
    {
        RuleFor(x => x.Resolution).NotEmpty().WithErrorCode("REQUIRED")
            .Must(r => r is AdminPaymentService.MatchedNoChange or AdminPaymentService.AcceptCashAmount
                or AdminPaymentService.CorrectWithReversal)
            .WithErrorCode("INVALID_VALUE");
        RuleFor(x => x.AcceptedCashAmount).NotNull().WithErrorCode("REQUIRED")
            .Must(a => a > 0 && CatalogInputRules.IsMoney(a)).WithErrorCode("OUT_OF_RANGE")
            .When(x => x.Resolution == AdminPaymentService.AcceptCashAmount);
        RuleFor(x => x.Reversal).NotNull().WithErrorCode("REQUIRED")
            .When(x => x.Resolution == AdminPaymentService.CorrectWithReversal);
        RuleFor(x => x.Reversal!.JournalId).NotNull().WithErrorCode("REQUIRED").OverridePropertyName("reversal.journalId")
            .When(x => x.Resolution == AdminPaymentService.CorrectWithReversal && x.Reversal is not null);
        RuleFor(x => x.Reversal!.CorrectAmount).NotNull().WithErrorCode("REQUIRED")
            .Must(a => a > 0 && CatalogInputRules.IsMoney(a)).WithErrorCode("OUT_OF_RANGE")
            .OverridePropertyName("reversal.correctAmount")
            .When(x => x.Resolution == AdminPaymentService.CorrectWithReversal && x.Reversal is not null);
        CatalogInputRules.RequireReason(this, x => x.Reason);
    }
}

public sealed class PaymentSearchInputValidator : AbstractValidator<PaymentSearchInput>
{
    public PaymentSearchInputValidator()
    {
        RuleFor(x => x.Q).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(100).WithErrorCode("TOO_LONG");
        RuleForEach(x => x.Filters!.Status).Must(s => Enum.TryParse<PaymentStatus>(s, out _))
            .WithErrorCode("INVALID_VALUE").When(x => x.Filters?.Status is not null);
        RuleFor(x => x.Page).GreaterThan(0).WithErrorCode("OUT_OF_RANGE").When(x => x.Page is not null);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100).WithErrorCode("OUT_OF_RANGE").When(x => x.PageSize is not null);
    }
}

public sealed class PayoutRunInputValidator : AbstractValidator<PayoutRunInput>
{
    public PayoutRunInputValidator()
    {
        RuleFor(x => x.PeriodStart).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.PeriodEnd).NotNull().WithErrorCode("REQUIRED");
    }
}

public sealed class ApproveRunInputValidator : AbstractValidator<ApproveRunInput>
{
    public ApproveRunInputValidator()
    {
        RuleFor(x => x.ConfirmTotal).NotNull().WithErrorCode("REQUIRED")
            .Must(a => a >= 0 && CatalogInputRules.IsMoney(a)).WithErrorCode("OUT_OF_RANGE");
        CatalogInputRules.RequireReason(this, x => x.Reason);
    }
}

public sealed class RecordTransferInputValidator : AbstractValidator<RecordTransferInput>
{
    public RecordTransferInputValidator()
    {
        RuleFor(x => x.TransferReference).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(100).WithErrorCode("TOO_LONG");
        RuleFor(x => x.TransferDate).NotNull().WithErrorCode("REQUIRED");
    }
}

public sealed class LineFailedInputValidator : AbstractValidator<LineFailedInput>
{
    public LineFailedInputValidator() => CatalogInputRules.RequireReason(this, x => x.Reason);
}

public sealed class AccountDecisionInputValidator : AbstractValidator<AccountDecisionInput>
{
    public AccountDecisionInputValidator() => CatalogInputRules.RequireReason(this, x => x.Reason);
}

/// <summary>Cash commission received outside a payout: bank, wallet (waits for OD-03b in practice) or cash at office.</summary>
public sealed class SettlementInputValidator : AbstractValidator<SettlementInput>
{
    public SettlementInputValidator()
    {
        RuleFor(x => x.ProviderId).NotNull().WithErrorCode("REQUIRED");
        RuleFor(x => x.Amount).NotNull().WithErrorCode("REQUIRED")
            .Must(a => a > 0 && CatalogInputRules.IsMoney(a)).WithErrorCode("OUT_OF_RANGE");
        RuleFor(x => x.Method).NotEmpty().WithErrorCode("REQUIRED")
            .Must(m => m is "BankTransfer" or "Wallet" or "CashAtOffice").WithErrorCode("INVALID_VALUE");
        RuleFor(x => x.Reference).NotEmpty().WithErrorCode("REQUIRED").MaximumLength(100).WithErrorCode("TOO_LONG");
        RuleFor(x => x.ReceivedOn).NotNull().WithErrorCode("REQUIRED");
    }
}

public sealed class ReconciliationRunInputValidator : AbstractValidator<ReconciliationRunInput>
{
    public ReconciliationRunInputValidator() => RuleFor(x => x.Date).NotNull().WithErrorCode("REQUIRED");
}
