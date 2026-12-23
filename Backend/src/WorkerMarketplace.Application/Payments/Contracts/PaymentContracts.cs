using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Payments;

namespace WorkerMarketplace.Application.Payments.Contracts;

/// <summary>POST /bookings/{id}/cash/record and …/cash/confirm: one item's purpose and the cash amount.</summary>
public sealed record CashAmountInput(string? Purpose, decimal? Amount);

/// <summary>PUT /bookings/{id}/payment-method.</summary>
public sealed record PaymentMethodInput(string? Method);

/// <summary>GET /bookings/{id}/payment: what the customer owes on a booking and how to pay it.</summary>
public sealed record BookingPaymentSummary(
    Guid BookingPublicId,
    string BookingNumber,
    BookingStatus BookingStatus,
    PaymentMethod PaymentMethod,
    bool PaymentActionsPaused,
    IReadOnlyList<PaymentItemView> Items);

public sealed record PaymentItemView(
    Guid PaymentPublicId,
    PaymentPurpose Purpose,
    PaymentMethod Method,
    PaymentGateway? OnlineProvider,
    PaymentStatus Status,
    decimal AmountDue,
    IReadOnlyList<PaymentLine> Lines,
    decimal? CashRecordedAmount,
    decimal? CustomerConfirmedAmount,
    int AttemptCount,
    PaymentAttempt? LastAttempt,
    DateTime? PaidAtUtc,
    bool ReceiptAvailable,
    IReadOnlyList<string> AllowedActions);

public sealed record PaymentLine(string Label, decimal Amount);

public sealed record PaymentAttempt(string Status, DateTime AtUtc, string? Reference);

/// <summary>The answer to the worker's cash record.</summary>
public sealed record CashRecorded(
    Guid PaymentPublicId,
    PaymentPurpose Purpose,
    PaymentStatus Status,
    decimal AmountDue,
    decimal CashRecordedAmount,
    bool DiffersFromDue,
    bool AwaitingCustomerConfirmation);

/// <summary>The answer to the customer's cash confirmation.</summary>
public sealed record CashConfirmed(
    Guid PaymentPublicId,
    PaymentStatus Status,
    decimal? CashRecordedAmount,
    decimal? CustomerConfirmedAmount,
    string? Message);

/// <summary>GET /bookings/{id}/receipt (FR-PAY-006, FR-PAY-021). No phone numbers (D-017); not a tax invoice (OD-04).</summary>
public sealed record Receipt(
    string ReceiptNumber,
    Guid PaymentPublicId,
    PaymentPurpose Purpose,
    string DocumentType,
    string BookingNumber,
    DateTime IssuedAtUtc,
    string? CustomerName,
    ReceiptProvider Provider,
    string Service,
    string? Area,
    IReadOnlyList<PaymentLine> Lines,
    decimal Total,
    ReceiptPayment Payment,
    IReadOnlyList<ReceiptRefund> Refunds,
    string? TaxNote);

public sealed record ReceiptProvider(string DisplayName, string Type, string? CompanyRegistrationNo, string? PanVatNo);

public sealed record ReceiptPayment(
    PaymentMethod Method,
    PaymentGateway? OnlineProvider,
    PaymentStatus Status,
    DateTime? PaidAtUtc,
    string? TransactionReference);

public sealed record ReceiptRefund(decimal Amount, string Method, string Status, string? ManualTransferRef,
    DateTime? ProcessedAtUtc);

/// <summary>POST /payments/initiate. The amount is never sent: the server takes it from the item.</summary>
public sealed record InitiatePaymentInput(Guid? BookingId, string? Purpose, string? ReturnUrl);

public sealed record OnlineCheckout(
    Guid PaymentPublicId,
    Guid AttemptId,
    decimal Amount,
    PaymentGateway OnlineProvider,
    CheckoutLaunch Launch,
    DateTime ExpiresAtUtc);

public sealed record CheckoutLaunch(string HttpMethod, string Url, IReadOnlyDictionary<string, string> FormFields);

/// <summary>POST /payments/{id}/verify. What the payment page sent back is used only to find the try.</summary>
public sealed record VerifyPaymentInput(Guid? AttemptId, IReadOnlyDictionary<string, string>? ProviderReturn);

/// <summary>The result of checking with the payment company: <c>Verification</c> is Verified, Failed or StillPending.</summary>
public sealed record PaymentVerification(
    Guid PaymentPublicId,
    PaymentStatus Status,
    string Verification,
    DateTime? PaidAtUtc,
    bool ReceiptAvailable);
