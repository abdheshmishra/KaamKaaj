using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Application.Payments;

/// <summary>Payment error codes (API_PAYMENTS_ADMIN_SUPPORT §1) and their messages.</summary>
public static class PaymentErrors
{
    public const string AlreadyPaid = "PAYMENT_ALREADY_PAID";
    public const string MethodIsOnline = "PAYMENT_METHOD_IS_ONLINE";
    public const string MethodIsCash = "PAYMENT_METHOD_IS_CASH";
    public const string VerificationPending = "PAYMENT_VERIFICATION_PENDING";
    public const string CashAlreadyRecorded = "CASH_ALREADY_RECORDED";
    public const string CashNotRecorded = "CASH_NOT_RECORDED";
    public const string DisputeOpen = "DISPUTE_OPEN";
    public const string ReceiptNotIssued = "RECEIPT_NOT_ISSUED";

    public static AppException Paid() =>
        new(ErrorKind.Conflict, AlreadyPaid, "This has already been paid.");

    public static AppException OnlineItem() =>
        new(ErrorKind.Conflict, MethodIsOnline, "The customer is paying this online, so no cash is recorded.");

    public static AppException PendingCheck() =>
        new(ErrorKind.Conflict, VerificationPending,
            "We're still checking an online payment for this. Please wait a moment and try again.");

    public static AppException CashRecorded() =>
        new(ErrorKind.Conflict, CashAlreadyRecorded, "Cash has already been recorded for this.");

    public static AppException NoCashYet() =>
        new(ErrorKind.Conflict, CashNotRecorded, "The worker hasn't recorded the cash yet.");

    public static AppException Dispute() =>
        new(ErrorKind.Conflict, DisputeOpen, "Payments are paused while the reported problem is being looked at.");

    public static AppException NoReceipt() =>
        new(ErrorKind.NotFound, ReceiptNotIssued, "Your receipt will be ready after the payment is recorded.");

    public static AppException Nothing(BookingStatus status, string message) =>
        BookingErrors.InvalidState(status, [], message);
}
