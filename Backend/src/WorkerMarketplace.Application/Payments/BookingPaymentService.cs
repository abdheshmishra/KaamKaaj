using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Communication;
using WorkerMarketplace.Application.Payments.Contracts;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Payments;

/// <summary>
/// The customer's side of paying for a booking (API_PAYMENTS_ADMIN_SUPPORT §1): what is owed, cash or online, the
/// cash confirmation and receipts. Restricted and suspended customers may still pay what they owe (FR-AUTH-012).
/// </summary>
public sealed class BookingPaymentService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IBookingCalendar calendar,
    BookingCharges charges,
    CashPayments cash,
    BookingLookups lookups,
    OutboxWriter outbox)
{
    public const string PayOnline = "payOnline";
    public const string SwitchToCash = "switchToCash";
    public const string SwitchToOnline = "switchToOnline";
    public const string ConfirmCash = "confirmCash";
    public const string ViewReceipt = "viewReceipt";

    private static readonly PaymentStatus[] Receipted =
        [PaymentStatus.Paid, PaymentStatus.PartiallyRefunded, PaymentStatus.Refunded];

    /// <summary>GET /bookings/{id}/payment.</summary>
    public async Task<BookingPaymentSummary> GetAsync(Guid bookingId, string language, CancellationToken ct)
    {
        var booking = await MyBookingAsync(bookingId, ct).ConfigureAwait(false);
        var items = await ShownItemsAsync(booking.Id, ct).ConfigureAwait(false);
        var itemIds = items.Select(i => i.Id).ToList();
        var transactions = await db.Set<PaymentTransaction>().AsNoTracking()
            .Where(t => itemIds.Contains(t.PaymentId)).OrderBy(t => t.Id)
            .ToListAsync(ct).ConfigureAwait(false);
        var service = (await lookups.ServicesAsync([booking.ServiceId], language, ct).ConfigureAwait(false))
            [booking.ServiceId].Name;

        var views = items.Select(item =>
        {
            var mine = transactions.Where(t => t.PaymentId == item.Id).ToList();
            var last = mine.LastOrDefault(t => t.Kind is PaymentTransactionKind.Verify or PaymentTransactionKind.Callback);
            return new PaymentItemView(item.PublicId, item.Purpose, item.Method, item.Gateway, item.Status, item.Amount,
                [new PaymentLine(LineLabel(booking, item.Purpose, service, language), item.Amount)],
                item.CashRecordedAmount, item.CustomerConfirmedAmount,
                mine.Count(t => t.Kind == PaymentTransactionKind.Initiate),
                last is null ? null : new PaymentAttempt(last.Status, last.ReceivedAt, last.GatewayReference),
                item.PaidAt, Receipted.Contains(item.Status),
                ActionsFor(booking, item, AwaitingCheck(mine, clock.UtcNow.UtcDateTime)));
        }).ToList();
        return new BookingPaymentSummary(booking.PublicId, booking.BookingNumber, booking.Status,
            booking.PaymentMethod, booking.HasOpenDispute, views);
    }

    /// <summary>
    /// PUT /bookings/{id}/payment-method: before completion the booking's choice; after it also the unpaid items and
    /// how the commission is collected. The provider is told.
    /// </summary>
    public async Task<BookingPaymentSummary> ChangeMethodAsync(Guid bookingId, PaymentMethodInput input,
        string language, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var method = Enum.Parse<PaymentMethod>(input.Method!);
        var found = await MyBookingAsync(bookingId, ct).ConfigureAwait(false);
        await InTransactionAsync(found, async (booking, _) =>
        {
            if (booking.HasOpenDispute)
            {
                throw PaymentErrors.Dispute();
            }

            var items = await charges.LiveItemsAsync(booking.Id, ct).ConfigureAwait(false);
            var unpaid = items.Where(i => i.Status == PaymentStatus.Pending).ToList();

            // "Pay in cash instead" (or online) after a failed online try: a new item takes the failed one's place.
            var failed = await FailedWithoutReplacementAsync(booking.Id, items, ct).ConfigureAwait(false);
            if (failed.Count > 0)
            {
                booking.PaymentMethod = method;
                foreach (var old in failed)
                {
                    unpaid.Add(await charges.NewItemAsync(booking, old.Purpose, old.Amount, ct).ConfigureAwait(false));
                }

                items = [.. items, .. unpaid.Where(u => u.Id == 0)];
            }

            if (booking.Status is BookingStatus.Cancelled or BookingStatus.Refunded && unpaid.Count == 0)
            {
                throw PaymentErrors.Nothing(booking.Status, "There is nothing left to pay on this booking.");
            }

            if (items.Count > 0 && unpaid.Count == 0)
            {
                throw items.Any(i => i.Status == PaymentStatus.CashMismatch)
                    ? PaymentErrors.Nothing(booking.Status, "These amounts are being reviewed.")
                    : PaymentErrors.Paid();
            }

            foreach (var item in unpaid.Where(i => i.Method != method))
            {
                if (item.CashRecordedAmount is not null)
                {
                    throw PaymentErrors.CashRecorded();
                }

                var attempts = await db.Set<PaymentTransaction>().AsNoTracking().Where(t => t.PaymentId == item.Id)
                    .OrderBy(t => t.Id).ToListAsync(ct).ConfigureAwait(false);
                if (AwaitingCheck(attempts, clock.UtcNow.UtcDateTime))
                {
                    throw PaymentErrors.PendingCheck();
                }

                item.Method = method;
                item.Gateway = charges.GatewayFor(method);
            }

            var commission = await db.Set<Commission>().FirstOrDefaultAsync(c => c.BookingId == booking.Id, ct)
                .ConfigureAwait(false);
            if (commission is not null && commission.Status == CommissionStatus.Pending
                && unpaid.Any(i => i.Purpose == PaymentPurpose.BookingPayment))
            {
                commission.CollectionMethod = BookingCharges.CollectionFor(method);
            }

            if (booking.PaymentMethod != method)
            {
                booking.PaymentMethod = method;
                outbox.Add("payment.method-changed", new { bookingId = booking.PublicId, method = method.ToString() },
                    $"payment.method-changed:{booking.PublicId}:{Guid.CreateVersion7():N}");
            }
        }, ct).ConfigureAwait(false);
        return await GetAsync(bookingId, language, ct).ConfigureAwait(false);
    }

    /// <summary>POST /bookings/{id}/cash/confirm.</summary>
    public async Task<CashConfirmed> ConfirmCashAsync(Guid bookingId, CashAmountInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var found = await MyBookingAsync(bookingId, ct).ConfigureAwait(false);
        Payment? item = null;
        await InTransactionAsync(found, async (booking, now) =>
        {
            item = await cash.ConfirmAsync(booking, Enum.Parse<PaymentPurpose>(input.Purpose!), input.Amount!.Value,
                now, ct).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
        return ConfirmedView(item!);
    }

    internal static CashConfirmed ConfirmedView(Payment item) =>
        new(item.PublicId, item.Status, item.CashRecordedAmount, item.CustomerConfirmedAmount,
            item.Status == PaymentStatus.CashMismatch ? "We'll review this. Nobody is penalised automatically." : null);

    /// <summary>GET /bookings/{id}/receipt — the receipt of a paid item.</summary>
    public async Task<Receipt> ReceiptAsync(Guid bookingId, Guid? paymentId, string language, CancellationToken ct)
    {
        var booking = await MyBookingAsync(bookingId, ct).ConfigureAwait(false);
        var items = await db.Set<Payment>().AsNoTracking().Where(p => p.BookingId == booking.Id)
            .OrderBy(p => p.Id).ToListAsync(ct).ConfigureAwait(false);
        Payment? item;
        if (paymentId is { } id)
        {
            item = items.FirstOrDefault(p => p.PublicId == id) ?? throw AppException.NotFound();
        }
        else
        {
            var receipted = items.Where(p => Receipted.Contains(p.Status)).ToList();
            item = receipted.FirstOrDefault(p => p.Purpose == PaymentPurpose.BookingPayment)
                   ?? receipted.FirstOrDefault(p => p.Purpose == PaymentPurpose.CancellationFee)
                   ?? receipted.FirstOrDefault();
        }

        if (item is null || !Receipted.Contains(item.Status) || item.ReceiptNumber is null)
        {
            throw PaymentErrors.NoReceipt();
        }

        var service = (await lookups.ServicesAsync([booking.ServiceId], language, ct).ConfigureAwait(false))
            [booking.ServiceId].Name;
        var areas = await lookups.AreasAsync([booking.WardId], language, ct).ConfigureAwait(false);
        var area = areas.TryGetValue(booking.WardId, out var a) ? $"{a.Municipality}, Ward {a.WardNo}" : null;
        var customerName = await db.Set<User>().AsNoTracking().Where(u => u.Id == booking.CustomerUserId)
            .Select(u => u.FullName).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        var provider = await db.Set<Provider>().AsNoTracking().FirstAsync(p => p.Id == booking.ProviderId, ct)
            .ConfigureAwait(false);
        var company = provider.Type == ProviderType.Company
            ? await db.Set<CompanyProfile>().AsNoTracking().FirstOrDefaultAsync(c => c.ProviderId == provider.Id, ct)
                .ConfigureAwait(false)
            : null;
        var reference = await db.Set<PaymentTransaction>().AsNoTracking()
            .Where(t => t.PaymentId == item.Id && t.Kind == PaymentTransactionKind.Verify && t.GatewayReference != null)
            .OrderByDescending(t => t.Id).Select(t => t.GatewayReference)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        var refunds = await db.Set<Refund>().AsNoTracking()
            .Where(r => r.PaymentId == item.Id && r.Status == RefundStatus.Processed).OrderBy(r => r.Id)
            .Select(r => new ReceiptRefund(r.Amount, r.Method.ToString(), r.Status.ToString(), r.ManualTransferRef,
                r.ProcessedAt))
            .ToListAsync(ct).ConfigureAwait(false);

        return new Receipt(item.ReceiptNumber, item.PublicId, item.Purpose, "Receipt", booking.BookingNumber,
            item.PaidAt ?? item.UpdatedAt ?? item.CreatedAt, customerName,
            new ReceiptProvider(provider.DisplayName, provider.Type.ToString(), company?.RegistrationNo,
                company?.PanVatNo),
            service, area,
            [new PaymentLine(LineLabel(booking, item.Purpose, service, language), item.Amount)],
            item.Amount,
            new ReceiptPayment(item.Method, item.Gateway, item.Status, item.PaidAt, reference),
            refunds, TaxNote: null);
    }

    /// <summary>
    /// The items shown to the customer: every live one, plus the latest Failed one of a purpose that has no live item
    /// (so they can try again or pay in cash).
    /// </summary>
    private async Task<List<Payment>> ShownItemsAsync(long bookingId, CancellationToken ct)
    {
        var all = await db.Set<Payment>().AsNoTracking().Where(p => p.BookingId == bookingId)
            .OrderBy(p => p.Id).ToListAsync(ct).ConfigureAwait(false);
        var live = all.Where(p => BookingCharges.LiveStatuses.Contains(p.Status)).ToList();
        var failed = all.Where(p => p.Status == PaymentStatus.Failed && live.All(l => l.Purpose != p.Purpose))
            .GroupBy(p => p.Purpose).Select(g => g.Last());
        return [.. live, .. failed];
    }

    private async Task<List<Payment>> FailedWithoutReplacementAsync(long bookingId, IReadOnlyList<Payment> live,
        CancellationToken ct)
    {
        var failed = await db.Set<Payment>().AsNoTracking()
            .Where(p => p.BookingId == bookingId && p.Status == PaymentStatus.Failed)
            .OrderBy(p => p.Id).ToListAsync(ct).ConfigureAwait(false);
        return failed.Where(f => live.All(l => l.Purpose != f.Purpose)).GroupBy(f => f.Purpose)
            .Select(g => g.Last()).ToList();
    }

    /// <summary>What the customer can do with an item now.</summary>
    internal static IReadOnlyList<string> ActionsFor(Booking booking, Payment item, bool awaitingCheck)
    {
        if (Receipted.Contains(item.Status))
        {
            return [ViewReceipt];
        }

        if (item.Status == PaymentStatus.Failed)
        {
            return booking.HasOpenDispute ? [] : [PayOnline, SwitchToCash];
        }

        if (booking.HasOpenDispute || item.Status != PaymentStatus.Pending)
        {
            return [];
        }

        var actions = new List<string>();
        if (item.Method == PaymentMethod.Online)
        {
            if (!awaitingCheck)
            {
                actions.Add(PayOnline);
                actions.Add(SwitchToCash);
            }
        }
        else
        {
            if (item.CashRecordedAmount is null)
            {
                actions.Add(SwitchToOnline);
            }
            else if (item.CustomerConfirmedAmount is null
                     && (item.Purpose == PaymentPurpose.CancellationFee || booking.Status == BookingStatus.Completed))
            {
                actions.Add(ConfirmCash);
            }
        }

        return actions;
    }

    /// <summary>
    /// The latest online try is still open: started, not expired, and the payment company has not given a final
    /// answer about it (so the customer can't pay twice).
    /// </summary>
    internal static bool AwaitingCheck(IReadOnlyList<PaymentTransaction> attempts, DateTime now)
    {
        var start = attempts.LastOrDefault(t => t.Kind == PaymentTransactionKind.Initiate);
        if (start is null)
        {
            return false;
        }

        var answered = attempts.Any(t => t.Id > start.Id && t.Kind == PaymentTransactionKind.Verify
                                         && t.Status is "Completed" or "Failed" or "Abandoned");
        if (answered)
        {
            return false;
        }

        using var payload = System.Text.Json.JsonDocument.Parse(start.PayloadJson ?? "{}");
        return payload.RootElement.TryGetProperty("expiresAtUtc", out var expires)
               && expires.TryGetDateTime(out var at) && now < at.ToUniversalTime();
    }

    private static string LineLabel(Booking booking, PaymentPurpose purpose, string service, string language) =>
        purpose switch
        {
            PaymentPurpose.BookingPayment => service,
            PaymentPurpose.InspectionFee => LocalText.Pick(language, "Inspection fee", "निरीक्षण शुल्क")!,
            _ => booking.BookingType == BookingType.Inspection
                ? LocalText.Pick(language, $"Inspection fee for cancelled booking {booking.BookingNumber}",
                    $"रद्द बुकिङ {booking.BookingNumber} को निरीक्षण शुल्क")!
                : LocalText.Pick(language, $"Visit fee for cancelled booking {booking.BookingNumber}",
                    $"रद्द बुकिङ {booking.BookingNumber} को भ्रमण शुल्क")!,
        };

    private async Task<Booking> MyBookingAsync(Guid bookingId, CancellationToken ct)
    {
        var customerId = currentUser.RequireUserId();
        return await db.Set<Booking>().AsNoTracking()
                   .FirstOrDefaultAsync(b => b.PublicId == bookingId && b.CustomerUserId == customerId, ct)
                   .ConfigureAwait(false)
               ?? throw AppException.NotFound();
    }

    /// <summary>Under the provider's lock (as every booking change), read the booking fresh, change and save.</summary>
    private async Task InTransactionAsync(Booking found, Func<Booking, DateTime, Task> change, CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            await calendar.LockProviderAsync(found.ProviderId, attemptToken).ConfigureAwait(false);
            var booking = await db.Set<Booking>().FirstAsync(b => b.Id == found.Id, attemptToken).ConfigureAwait(false);
            await db.Entry(booking).ReloadAsync(attemptToken).ConfigureAwait(false);
            await change(booking, clock.UtcNow.UtcDateTime).ConfigureAwait(false);
            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }
}
