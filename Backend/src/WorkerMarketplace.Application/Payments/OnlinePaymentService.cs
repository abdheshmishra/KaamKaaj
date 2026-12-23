using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Communication;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Application.Payments.Contracts;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Payments;
using static WorkerMarketplace.Core.Payments.LedgerAccountType;

namespace WorkerMarketplace.Application.Payments;

/// <summary>
/// Paying online (API_PAYMENTS_ADMIN_SUPPORT §1, D-104 step 9.3). An item becomes Paid only when the payment
/// company's own check says it was paid for exactly the amount due (FR-PAY-003) — through the customer's "verify"
/// or the company's signed callback, whichever comes first; the other then finds it already Paid, so the ledger gets
/// one journal (L-2). Every exchange is kept in <c>pay.PaymentTransactions</c>.
/// </summary>
public sealed partial class OnlinePaymentService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IBookingCalendar calendar,
    BookingCharges charges,
    Ledger ledger,
    IReceiptNumbers receipts,
    IPaymentGateway gateway,
    OutboxWriter outbox,
    IOptions<PaymentOptions> options,
    ILogger<OnlinePaymentService> logger)
{
    public const string Verified = "Verified";
    public const string Failed = "Failed";
    public const string StillPending = "StillPending";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>POST /payments/initiate: open the payment company's checkout for a due item.</summary>
    public async Task<OnlineCheckout> InitiateAsync(InitiatePaymentInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (!options.Value.ReturnUrlPrefixes.Any(prefix =>
                input.ReturnUrl!.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
        {
            throw FieldErrors.Invalid("returnUrl", "NOT_ALLOWED", "This return address is not one of our apps.");
        }

        var purpose = Enum.Parse<PaymentPurpose>(input.Purpose!);
        var customerId = currentUser.RequireUserId();
        var found = await db.Set<Booking>().AsNoTracking()
                        .Where(b => b.PublicId == input.BookingId && b.CustomerUserId == customerId)
                        .Select(b => new { b.Id, b.ProviderId })
                        .FirstOrDefaultAsync(ct).ConfigureAwait(false)
                    ?? throw AppException.NotFound();

        // 1. Under the provider's lock: the item is due, online, not paid and not being checked; a Failed item is
        //    followed by a new one (FR-PAY-024).
        Payment item = null!;
        Booking booking = null!;
        await InTransactionAsync(found.ProviderId, async now =>
        {
            booking = await db.Set<Booking>().FirstAsync(b => b.Id == found.Id, ct).ConfigureAwait(false);
            await db.Entry(booking).ReloadAsync(ct).ConfigureAwait(false);
            item = await DueItemAsync(booking, purpose, now, ct).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        // 2. The payment company, outside the lock.
        var attemptId = Guid.CreateVersion7();
        GatewayCheckout checkout;
        try
        {
            checkout = await gateway.StartAsync(new GatewayCheckoutRequest(attemptId, item.Amount,
                $"{booking.BookingNumber} {item.Purpose}", input.ReturnUrl!), ct).ConfigureAwait(false);
        }
        catch (PaymentGatewayUnavailableException error)
        {
            LogGatewayDown(error, "start");
            throw PaymentErrors.GatewayDown();
        }

        // 3. The try is written down; nothing changes on the item and nothing goes to the ledger. It counts as open
        //    (no second try) until the payment company answers or the checkout time runs out.
        var expiresAt = clock.UtcNow.UtcDateTime.AddMinutes(options.Value.CheckoutMinutes);
        db.Set<PaymentTransaction>().Add(new PaymentTransaction
        {
            PaymentId = item.Id,
            Kind = PaymentTransactionKind.Initiate,
            Gateway = gateway.Name,
            Status = "Initiated",
            Amount = item.Amount,
            PayloadJson = JsonSerializer.Serialize(new
            {
                attemptId,
                checkoutId = checkout.CheckoutId,
                expiresAtUtc = expiresAt,
                returnUrl = input.ReturnUrl,
            }, Json),
            ReceivedAt = clock.UtcNow.UtcDateTime,
        });
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        return new OnlineCheckout(item.PublicId, attemptId, item.Amount, gateway.Name,
            new CheckoutLaunch(checkout.HttpMethod, checkout.Url, checkout.FormFields), expiresAt);
    }

    /// <summary>POST /payments/{id}/verify: ask the payment company. What the browser came back with is ignored.</summary>
    public async Task<PaymentVerification> VerifyAsync(Guid paymentId, VerifyPaymentInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var customerId = currentUser.RequireUserId();
        var payment = await (from p in db.Set<Payment>().AsNoTracking()
                             join b in db.Set<Booking>() on p.BookingId equals b.Id
                             where p.PublicId == paymentId && b.CustomerUserId == customerId
                             select p)
                          .FirstOrDefaultAsync(ct).ConfigureAwait(false)
                      ?? throw AppException.NotFound();
        if (payment.Status is PaymentStatus.Refunded or PaymentStatus.PartiallyRefunded)
        {
            throw PaymentErrors.Nothing(BookingStatus.Completed, "This payment has been refunded.");
        }

        var attempts = await AttemptsAsync(payment.Id, ct).ConfigureAwait(false);
        var attempt = attempts.Find(a => a.AttemptId == input.AttemptId);
        if (attempt.CheckoutId is null)
        {
            throw AppException.NotFound();
        }

        return await ConfirmAsync(payment.Id, attempt.CheckoutId, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// POST /payments/webhook/{provider}: the payment company's callback. A wrong signature is refused; a callback
    /// already received is answered without doing anything again; an unknown checkout is noted for reconciliation.
    /// The callback itself is never trusted: the company is asked again before anything is marked Paid.
    /// </summary>
    public async Task ReceiveCallbackAsync(string provider, string body, string? signature, CancellationToken ct)
    {
        if (!string.Equals(provider, RouteNameOf(gateway.Name), StringComparison.OrdinalIgnoreCase))
        {
            throw AppException.NotFound();
        }

        var callback = gateway.ReadCallback(body, signature);
        if (callback is null)
        {
            LogBadSignature(provider);
            throw PaymentErrors.BadSignature();
        }

        var initiate = await db.Set<PaymentTransaction>().AsNoTracking()
            .Where(t => t.Kind == PaymentTransactionKind.Initiate && t.Gateway == gateway.Name
                        && t.PayloadJson!.Contains(callback.CheckoutId))
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (initiate is null)
        {
            await NoteUnknownAsync(callback, ct).ConfigureAwait(false);
            return;
        }

        if (callback.TransactionId is not null && await db.Set<PaymentTransaction>().AnyAsync(t =>
                t.Gateway == gateway.Name && t.GatewayReference == callback.TransactionId
                && t.Kind == PaymentTransactionKind.Callback, ct).ConfigureAwait(false))
        {
            return; // the same callback again
        }

        db.Set<PaymentTransaction>().Add(new PaymentTransaction
        {
            PaymentId = initiate.PaymentId,
            Kind = PaymentTransactionKind.Callback,
            Gateway = gateway.Name,
            GatewayReference = callback.TransactionId,
            Status = Truncate(callback.Status, 30),
            Amount = callback.Amount,
            PayloadJson = callback.PayloadJson,
            ReceivedAt = clock.UtcNow.UtcDateTime,
        });
        try
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (DbUpdateException error) when (error is not DbUpdateConcurrencyException)
        {
            return; // the same callback arrived at the same moment: the other request handles it
        }

        await ConfirmAsync(initiate.PaymentId, callback.CheckoutId, ct).ConfigureAwait(false);
    }

    /// <summary>The route word for a payment company: test-gateway, esewa, khalti.</summary>
    public static string RouteNameOf(PaymentGateway name) => name switch
    {
        PaymentGateway.TestGateway => "test-gateway",
        _ => name.ToString().ToLowerInvariant(),
    };

    /// <summary>
    /// Ask the payment company about one checkout, then — under the provider's lock — record its answer and act on
    /// it. An item that is already Paid stays as it is, with no new transaction or journal.
    /// </summary>
    private async Task<PaymentVerification> ConfirmAsync(long paymentId, string checkoutId, CancellationToken ct)
    {
        GatewayCheck check;
        try
        {
            check = await gateway.CheckAsync(checkoutId, ct).ConfigureAwait(false);
        }
        catch (PaymentGatewayUnavailableException error)
        {
            LogGatewayDown(error, "check");
            throw PaymentErrors.GatewayDown();
        }

        var providerId = await (from p in db.Set<Payment>()
                                join b in db.Set<Booking>() on p.BookingId equals b.Id
                                where p.Id == paymentId
                                select b.ProviderId).FirstAsync(ct).ConfigureAwait(false);
        var verification = StillPending;
        Payment item = null!;
        await InTransactionAsync(providerId, async now =>
        {
            item = await db.Set<Payment>().FirstAsync(p => p.Id == paymentId, ct).ConfigureAwait(false);
            await db.Entry(item).ReloadAsync(ct).ConfigureAwait(false);
            if (item.Status is PaymentStatus.Paid or PaymentStatus.PartiallyRefunded or PaymentStatus.Refunded)
            {
                verification = Verified;
                return;
            }

            if (item.Status != PaymentStatus.Pending)
            {
                verification = Failed;
                return;
            }

            // A completed payment's reference is stored once; seeing it again means it was handled already.
            if (check.State == GatewayPaymentState.Completed && check.TransactionId is not null
                && await db.Set<PaymentTransaction>().AnyAsync(t => t.Gateway == gateway.Name
                    && t.GatewayReference == check.TransactionId && t.Kind == PaymentTransactionKind.Verify, ct)
                    .ConfigureAwait(false))
            {
                verification = Failed; // amount was wrong last time; the item stays Pending
                return;
            }

            db.Set<PaymentTransaction>().Add(new PaymentTransaction
            {
                PaymentId = item.Id,
                Kind = PaymentTransactionKind.Verify,
                Gateway = gateway.Name,
                GatewayReference = check.State == GatewayPaymentState.Completed ? check.TransactionId : null,
                Status = check.State.ToString(),
                Amount = check.Amount,
                PayloadJson = check.PayloadJson,
                ReceivedAt = now,
            });

            var booking = await db.Set<Booking>().FirstAsync(b => b.Id == item.BookingId, ct).ConfigureAwait(false);
            switch (check.State)
            {
                case GatewayPaymentState.Completed when check.Amount == item.Amount:
                    await MarkPaidAsync(booking, item, now, ct).ConfigureAwait(false);
                    verification = Verified;
                    break;
                case GatewayPaymentState.Completed:
                    // Paid, but not the amount due: not Paid here; the difference is looked at (§11).
                    db.Set<ReconciliationException>().Add(new ReconciliationException
                    {
                        RunDate = DateOnly.FromDateTime(SlotGrid.ToNepal(now)),
                        Gateway = gateway.Name,
                        GatewayReference = check.TransactionId,
                        PaymentId = item.Id,
                        ExceptionType = ReconciliationExceptionType.AmountMismatch,
                        PlatformAmount = item.Amount,
                        GatewayAmount = check.Amount,
                        Status = ReconciliationStatus.Open,
                    });
                    verification = Failed;
                    break;
                case GatewayPaymentState.Abandoned:
                    // The company confirms it failed and the customer left the checkout (FR-PAY-024): a new try
                    // makes a new item.
                    item.Status = PaymentStatus.Failed;
                    verification = Failed;
                    break;
                case GatewayPaymentState.Failed:
                    verification = Failed; // stays Pending: try again or pay in cash
                    break;
                default:
                    verification = StillPending;
                    break;
            }
        }, ct).ConfigureAwait(false);

        var receipted = item.Status is PaymentStatus.Paid or PaymentStatus.PartiallyRefunded or PaymentStatus.Refunded;
        return new PaymentVerification(item.PublicId, item.Status, verification, item.PaidAt, receipted);
    }

    /// <summary>L-2: the money is with the platform's payment account, and the customer owes nothing more.</summary>
    private async Task MarkPaidAsync(Booking booking, Payment item, DateTime now, CancellationToken ct)
    {
        item.Status = PaymentStatus.Paid;
        item.VerifiedAt = now;
        item.PaidAt = now;
        item.ReceiptNumber = await receipts.NextReceiptNumberAsync(ct).ConfigureAwait(false);
        await ledger.PostAsync(
            new LedgerJournal($"L-2 online payment for {item.Purpose} on {booking.BookingNumber}")
                { BookingId = booking.Id, PaymentId = item.Id }
                .Debit(PaymentClearing, item.Amount)
                .Credit(CustomerReceivable, item.Amount),
            ct).ConfigureAwait(false);
        outbox.Add("payment.paid", new { bookingId = booking.PublicId, paymentId = item.PublicId },
            $"payment.paid:{item.PublicId}");
    }

    /// <summary>The live item for the purpose that can be paid online now, made again after a Failed one.</summary>
    private async Task<Payment> DueItemAsync(Booking booking, PaymentPurpose purpose, DateTime now,
        CancellationToken ct)
    {
        if (booking.HasOpenDispute)
        {
            throw PaymentErrors.Dispute();
        }

        var item = (await charges.LiveItemsAsync(booking.Id, ct).ConfigureAwait(false))
            .FirstOrDefault(i => i.Purpose == purpose);
        if (item is null)
        {
            var failed = await db.Set<Payment>().Where(p => p.BookingId == booking.Id && p.Purpose == purpose
                                                            && p.Status == PaymentStatus.Failed)
                .OrderByDescending(p => p.Id).FirstOrDefaultAsync(ct).ConfigureAwait(false)
                ?? throw PaymentErrors.NothingDue();
            booking.PaymentMethod = PaymentMethod.Online;
            item = await charges.NewItemAsync(booking, purpose, failed.Amount, ct).ConfigureAwait(false);
            await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);
            return item;
        }

        if (item.Status is PaymentStatus.Paid or PaymentStatus.PartiallyRefunded or PaymentStatus.Refunded)
        {
            throw PaymentErrors.Paid();
        }

        if (item.Status == PaymentStatus.CashMismatch)
        {
            throw PaymentErrors.Nothing(booking.Status, "These amounts are being reviewed.");
        }

        if (item.Method == PaymentMethod.Cash)
        {
            throw PaymentErrors.CashItem();
        }

        var attempts = await db.Set<PaymentTransaction>().AsNoTracking().Where(t => t.PaymentId == item.Id)
            .OrderBy(t => t.Id).ToListAsync(ct).ConfigureAwait(false);
        if (BookingPaymentService.AwaitingCheck(attempts, now))
        {
            throw PaymentErrors.PendingCheck();
        }

        return item;
    }

    private async Task<List<(Guid AttemptId, string CheckoutId)>> AttemptsAsync(long paymentId, CancellationToken ct)
    {
        var initiates = await db.Set<PaymentTransaction>().AsNoTracking()
            .Where(t => t.PaymentId == paymentId && t.Kind == PaymentTransactionKind.Initiate)
            .Select(t => t.PayloadJson).ToListAsync(ct).ConfigureAwait(false);
        return initiates.Select(json => JsonSerializer.Deserialize<InitiatePayload>(json!, Json)!)
            .Select(p => (p.AttemptId, p.CheckoutId)).ToList();
    }

    /// <summary>A callback for a checkout this platform never started: noted once for reconciliation (§11).</summary>
    private async Task NoteUnknownAsync(GatewayCallback callback, CancellationToken ct)
    {
        var reference = callback.TransactionId ?? callback.CheckoutId;
        if (await db.Set<ReconciliationException>().AnyAsync(e => e.Gateway == gateway.Name
                && e.GatewayReference == reference
                && e.ExceptionType == ReconciliationExceptionType.MissingOnPlatform, ct).ConfigureAwait(false))
        {
            return;
        }

        db.Set<ReconciliationException>().Add(new ReconciliationException
        {
            RunDate = DateOnly.FromDateTime(SlotGrid.ToNepal(clock.UtcNow.UtcDateTime)),
            Gateway = gateway.Name,
            GatewayReference = Truncate(reference, 100),
            ExceptionType = ReconciliationExceptionType.MissingOnPlatform,
            GatewayAmount = callback.Amount,
            Status = ReconciliationStatus.Open,
        });
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private async Task InTransactionAsync(long providerId, Func<DateTime, Task> change, CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            await calendar.LockProviderAsync(providerId, attemptToken).ConfigureAwait(false);
            await change(clock.UtcNow.UtcDateTime).ConfigureAwait(false);
            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    private sealed record InitiatePayload(Guid AttemptId, string CheckoutId, DateTime ExpiresAtUtc);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The payment company could not be reached ({Step})")]
    private partial void LogGatewayDown(Exception error, string step);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Payment callback for {Provider} refused: wrong signature")]
    private partial void LogBadSignature(string provider);
}
