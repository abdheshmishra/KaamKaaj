using WorkerMarketplace.Core.Payments;

namespace WorkerMarketplace.Application.Abstractions;

/// <summary>
/// The online payment company (D-104): start a checkout, ask it whether a checkout was paid, and read its signed
/// callbacks. Only its own check counts — what the customer's browser comes back with is never trusted (FR-PAY-003).
/// It also gives a daily report of what it settled (step 9.7).
/// </summary>
public interface IPaymentGateway
{
    PaymentGateway Name { get; }

    /// <summary>Throws <see cref="PaymentGatewayUnavailableException"/> when the company can't be reached.</summary>
    Task<GatewayCheckout> StartAsync(GatewayCheckoutRequest request, CancellationToken ct);

    /// <summary>The company's own answer about a checkout (its verify API).</summary>
    Task<GatewayCheck> CheckAsync(string checkoutId, CancellationToken ct);

    /// <summary>A callback whose signature is right, or null.</summary>
    GatewayCallback? ReadCallback(string body, string? signature);

    /// <summary>
    /// Sends money back for a paid transaction. <c>RefundKey</c> is the company's idempotency key (the refund's public
    /// id), so asking again after a failure never refunds twice. Throws <see cref="PaymentGatewayUnavailableException"/>
    /// when the company can't be reached.
    /// </summary>
    Task<GatewayRefund> RefundAsync(GatewayRefundRequest request, CancellationToken ct);

    /// <summary>
    /// The company's report of the payments it completed on one Nepal day, or null when the report is not ready yet.
    /// Throws <see cref="PaymentGatewayUnavailableException"/> when the company can't be reached.
    /// </summary>
    Task<GatewayReport?> ReportAsync(DateOnly day, CancellationToken ct);
}

/// <summary>One completed payment in the company's daily report.</summary>
public sealed record GatewayReportLine(string TransactionId, string? CheckoutId, decimal Amount, string Status);

public sealed record GatewayReport(DateOnly Day, IReadOnlyList<GatewayReportLine> Lines);

public sealed record GatewayRefundRequest(Guid RefundKey, string TransactionId, decimal Amount);

/// <summary>The company's answer: <c>Processed</c> with its reference, or not (<c>Reference</c> may be empty).</summary>
public sealed record GatewayRefund(bool Processed, string? Reference, string PayloadJson);

public sealed record GatewayCheckoutRequest(Guid AttemptId, decimal Amount, string Description, string ReturnUrl);

/// <summary>
/// A started checkout: open <c>Url</c> with GET, or POST the form fields to it; <c>PayloadJson</c> is what was exchanged,
/// without secrets, for the transaction log.
/// </summary>
public sealed record GatewayCheckout(string CheckoutId, string HttpMethod, string Url,
    IReadOnlyDictionary<string, string> FormFields, DateTime ExpiresAtUtc, string PayloadJson);

public enum GatewayPaymentState
{
    /// <summary>Not finished yet (the customer is still on the checkout page).</summary>
    Pending,

    Completed,

    /// <summary>The payment did not go through; the customer may try again.</summary>
    Failed,

    /// <summary>The customer cancelled at the checkout (FR-PAY-024).</summary>
    Abandoned,
}

public sealed record GatewayCheck(GatewayPaymentState State, decimal? Amount, string? TransactionId, string PayloadJson);

public sealed record GatewayCallback(string CheckoutId, string? TransactionId, string Status, decimal? Amount,
    string PayloadJson);

public sealed class PaymentGatewayUnavailableException : Exception
{
    public PaymentGatewayUnavailableException() : base("The payment company can't be reached.") { }

    public PaymentGatewayUnavailableException(string message) : base(message) { }

    public PaymentGatewayUnavailableException(string message, Exception inner) : base(message, inner) { }
}
