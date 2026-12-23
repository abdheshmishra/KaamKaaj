using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Communication;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Payments;
using static WorkerMarketplace.Core.Payments.LedgerAccountType;

namespace WorkerMarketplace.Application.Payments;

/// <summary>
/// Cash (FR-PAY-002, FR-PAY-016): the worker records what they received, the customer confirms what they paid. Equal
/// to the amount due on both sides → Paid with a receipt number and journal L-3; anything else → CashMismatch for an
/// admin to look at, with no ledger lines until then and nobody penalised automatically (FR-TRS-004). Callers hold
/// the provider's lock and the transaction, and save.
/// </summary>
public sealed class CashPayments(
    BookingCharges charges,
    Ledger ledger,
    IReceiptNumbers receipts,
    IAppDbContext db,
    OutboxWriter outbox)
{
    /// <summary>The worker records cash received for one item.</summary>
    public async Task<Payment> RecordAsync(Booking booking, PaymentPurpose purpose, decimal amount, long userId,
        DateTime now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(booking);
        if (booking.HasOpenDispute)
        {
            throw PaymentErrors.Dispute();
        }

        var item = await ItemForCashAsync(booking, purpose, forRecording: true, ct).ConfigureAwait(false);
        if (item.CashRecordedAmount is not null)
        {
            throw PaymentErrors.CashRecorded();
        }

        item.CashRecordedAmount = amount;
        item.CashRecordedByUserId = userId;
        item.CashRecordedAt = now;
        outbox.Add("payment.cash-recorded", new { bookingId = booking.PublicId, paymentId = item.PublicId },
            $"payment.cash-recorded:{item.PublicId}");
        if (item.CustomerConfirmedAmount is not null)
        {
            await SettleAsync(booking, item, now, ct).ConfigureAwait(false);
        }

        return item;
    }

    /// <summary>The customer confirms the cash they paid for one item.</summary>
    public async Task<Payment> ConfirmAsync(Booking booking, PaymentPurpose purpose, decimal amount, DateTime now,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(booking);
        if (booking.HasOpenDispute)
        {
            throw PaymentErrors.Dispute();
        }

        var item = await ItemForCashAsync(booking, purpose, forRecording: false, ct).ConfigureAwait(false);
        if (item.CashRecordedAmount is null)
        {
            throw PaymentErrors.NoCashYet();
        }

        item.CustomerConfirmedAmount = amount;
        item.CustomerConfirmedAt = now;
        await SettleAsync(booking, item, now, ct).ConfigureAwait(false);
        return item;
    }

    /// <summary>
    /// The live cash item for the purpose, at a point where cash can be handled: the job's items from hand-in (the
    /// customer confirms only once the job is complete), a fee once the booking is cancelled.
    /// </summary>
    private async Task<Payment> ItemForCashAsync(Booking booking, PaymentPurpose purpose, bool forRecording,
        CancellationToken ct)
    {
        Payment? item;
        if (purpose == PaymentPurpose.CancellationFee)
        {
            item = booking.Status == BookingStatus.Cancelled
                ? (await charges.LiveItemsAsync(booking.Id, ct).ConfigureAwait(false))
                    .FirstOrDefault(i => i.Purpose == purpose)
                : null;
            if (item is null)
            {
                throw PaymentErrors.Nothing(booking.Status, "There is no cancellation fee to pay on this booking.");
            }
        }
        else
        {
            var handedIn = forRecording
                ? booking.Status is BookingStatus.WorkSubmitted or BookingStatus.Completed
                : booking.Status == BookingStatus.Completed;
            if (!handedIn)
            {
                throw PaymentErrors.Nothing(booking.Status, forRecording
                    ? "Cash can be recorded once the work is handed in."
                    : "You confirm the cash when you confirm the job is complete.");
            }

            item = (await charges.CompletionItemsAsync(booking, ct).ConfigureAwait(false))
                .FirstOrDefault(i => i.Purpose == purpose)
                ?? throw PaymentErrors.Nothing(booking.Status, "Nothing of this kind is due on this booking.");
        }

        if (item.Status is PaymentStatus.Paid or PaymentStatus.PartiallyRefunded or PaymentStatus.Refunded)
        {
            throw PaymentErrors.Paid();
        }

        if (item.Status == PaymentStatus.CashMismatch)
        {
            throw PaymentErrors.Nothing(booking.Status, "These amounts are already being reviewed.");
        }

        if (item.Method != PaymentMethod.Cash)
        {
            throw PaymentErrors.OnlineItem();
        }

        return item;
    }

    /// <summary>Both amounts are in: Paid (L-3) when they equal the amount due, otherwise a mismatch to review.</summary>
    private async Task SettleAsync(Booking booking, Payment item, DateTime now, CancellationToken ct)
    {
        if (item.CashRecordedAmount == item.Amount && item.CustomerConfirmedAmount == item.Amount)
        {
            await MarkPaidAsync(booking, item, now, ct).ConfigureAwait(false);
            return;
        }

        item.Status = PaymentStatus.CashMismatch;
        db.Set<ReconciliationException>().Add(new ReconciliationException
        {
            RunDate = DateOnly.FromDateTime(SlotGrid.ToNepal(now)),
            PaymentId = item.Id,
            ExceptionType = ReconciliationExceptionType.CashMismatch,
            PlatformAmount = item.Amount,
            Status = ReconciliationStatus.Open,
        });
        outbox.Add("payment.cash-mismatch", new { bookingId = booking.PublicId, paymentId = item.PublicId },
            $"payment.cash-mismatch:{item.PublicId}");
    }

    /// <summary>
    /// Paid in cash (L-3): the worker keeps the cash, so what the platform owes them goes down by their share and
    /// they owe the commission (D-014). Cancellation fees carry no commission.
    /// </summary>
    internal async Task MarkPaidAsync(Booking booking, Payment item, DateTime now, CancellationToken ct)
    {
        item.Status = PaymentStatus.Paid;
        item.PaidAt = now;
        item.ReceiptNumber = await receipts.NextReceiptNumberAsync(ct).ConfigureAwait(false);
        var p = item.Amount;
        var cp = BookingCharges.HasCommission(item.Purpose) ? BookingCharges.CommissionOn(p, booking.CommissionPercent) : 0;
        await ledger.PostAsync(
            new LedgerJournal($"L-3 cash paid for {item.Purpose} on {booking.BookingNumber}")
                { BookingId = booking.Id, PaymentId = item.Id }
                .Debit(CashHeldByProvider, p, booking.ProviderId)
                .Debit(ProviderPayable, p - cp, booking.ProviderId)
                .Debit(ProviderCashCommissionDue, cp, booking.ProviderId)
                .Credit(CustomerReceivable, p)
                .Credit(CashHeldByProvider, p, booking.ProviderId),
            ct).ConfigureAwait(false);
        outbox.Add("payment.paid", new { bookingId = booking.PublicId, paymentId = item.PublicId },
            $"payment.paid:{item.PublicId}");
    }
}
