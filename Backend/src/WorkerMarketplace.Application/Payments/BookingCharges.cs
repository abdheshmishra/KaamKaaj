using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Payments;
using static WorkerMarketplace.Core.Payments.LedgerAccountType;

namespace WorkerMarketplace.Application.Payments;

/// <summary>
/// What a customer owes on a booking (FR-PAY-001, D-104 step 9.2). The server alone makes the payment items, from the
/// booking's own amounts — never from the client (FR-PAY-003):
/// <list type="bullet">
/// <item>completed: the job price, plus the inspection fee of an inspection booking, both with commission at the
/// percent saved on the booking (FR-PAY-008, FR-PAY-018) — journal L-1 each;</item>
/// <item>cancelled with a fee the customer caused: the visit or inspection fee, without commission (FR-PAY-018,
/// FR-PAY-025) — journal L-1v.</item>
/// </list>
/// Everything is written with the booking change, in the caller's transaction.
/// </summary>
public sealed class BookingCharges(IAppDbContext db, Ledger ledger, IOptions<PaymentOptions> options)
{
    /// <summary>Items that still count: a Failed one is history, and another may be made for the same purpose.</summary>
    internal static readonly PaymentStatus[] LiveStatuses =
        [PaymentStatus.Pending, PaymentStatus.Paid, PaymentStatus.CashMismatch, PaymentStatus.PartiallyRefunded,
         PaymentStatus.Refunded];

    /// <summary>Commission on an amount, rounded to the paisa (half away from zero).</summary>
    public static decimal CommissionOn(decimal amount, decimal percent) =>
        Math.Round(amount * percent / 100m, 2, MidpointRounding.AwayFromZero);

    /// <summary>Commission is taken on the job price and inspection fees, never on cancellation fees.</summary>
    public static bool HasCommission(PaymentPurpose purpose) => purpose != PaymentPurpose.CancellationFee;

    /// <summary>The amounts due when the job is done.</summary>
    internal static IReadOnlyList<(PaymentPurpose Purpose, decimal Amount)> DueOnCompletion(Booking booking)
    {
        var due = new List<(PaymentPurpose, decimal)>();
        if ((booking.FinalAmount ?? booking.EstimatedTotal ?? 0) is var price and > 0)
        {
            due.Add((PaymentPurpose.BookingPayment, price));
        }

        if (booking.BookingType == BookingType.Inspection && booking.InspectionFee is > 0)
        {
            due.Add((PaymentPurpose.InspectionFee, booking.InspectionFee.Value));
        }

        return due;
    }

    /// <summary>
    /// The items due on completion, made if missing (also used when the worker records cash at hand-in, before the
    /// customer confirms). New items are added to the pending changes, not saved.
    /// </summary>
    public async Task<List<Payment>> CompletionItemsAsync(Booking booking, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(booking);
        var items = await LiveItemsAsync(booking.Id, ct).ConfigureAwait(false);
        var result = new List<Payment>();
        foreach (var (purpose, amount) in DueOnCompletion(booking))
        {
            result.Add(items.FirstOrDefault(i => i.Purpose == purpose)
                       ?? await NewItemAsync(booking, purpose, amount, ct).ConfigureAwait(false));
        }

        return result;
    }

    /// <summary>The booking has just become Completed: items, the commission row and journal L-1 for each item.</summary>
    public async Task OnCompletedAsync(Booking booking, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(booking);
        var items = await CompletionItemsAsync(booking, ct).ConfigureAwait(false);
        if (items.Count == 0)
        {
            return; // a free follow-up visit: nothing is owed
        }

        // Saved first (same transaction) so the ledger lines can point at the items.
        await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);

        var gross = items.Sum(i => i.Amount);
        var commission = items.Sum(i => CommissionOn(i.Amount, booking.CommissionPercent));
        db.Set<Commission>().Add(new Commission
        {
            BookingId = booking.Id,
            CommissionPercent = booking.CommissionPercent,
            GrossAmount = gross,
            CommissionAmount = commission,
            NetAmount = gross - commission,
            CollectionMethod = CollectionFor(booking.PaymentMethod),
            Status = CommissionStatus.Pending,
        });

        foreach (var item in items)
        {
            var c = CommissionOn(item.Amount, booking.CommissionPercent);
            await ledger.PostAsync(
                new LedgerJournal($"L-1 {item.Purpose} due on {booking.BookingNumber}")
                    { BookingId = booking.Id, PaymentId = item.Id }
                    .Debit(CustomerReceivable, item.Amount)
                    .Credit(ProviderPayable, item.Amount - c, booking.ProviderId)
                    .Credit(PlatformCommission, c),
                ct).ConfigureAwait(false);
        }
    }

    /// <summary>The booking has just been cancelled: a fee the customer caused becomes due (L-1v).</summary>
    public async Task OnCancelledAsync(Booking booking, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(booking);
        if (booking.CancelCustomerCaused != true || booking.CancellationFee is not > 0)
        {
            return;
        }

        var item = await NewItemAsync(booking, PaymentPurpose.CancellationFee, booking.CancellationFee.Value, ct)
            .ConfigureAwait(false);
        await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);
        await ledger.PostAsync(
            new LedgerJournal($"L-1v cancellation fee due on {booking.BookingNumber}")
                { BookingId = booking.Id, PaymentId = item.Id }
                .Debit(CustomerReceivable, item.Amount)
                .Credit(ProviderPayable, item.Amount, booking.ProviderId),
            ct).ConfigureAwait(false);
    }

    /// <summary>
    /// A dispute settled with a lower price before anything was paid (FR-DSP-012). The job-price item's due journal is
    /// reversed (L-11) and posted again on the reduced amount: L-1p when the provider is at fault (commission on the
    /// reduced amount), L-1q when the platform is (the provider still gets F − C; the platform keeps C − Cd and bears
    /// D − Cd). The commission row follows: Gross = what the provider's side is credited with before commission.
    /// </summary>
    internal async Task ReducePriceAsync(Booking booking, decimal reduction, FaultParty fault, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(booking);

        // The completion just before (same transaction) may still have its journal only in the pending changes.
        await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);
        var item = (await LiveItemsAsync(booking.Id, ct).ConfigureAwait(false))
            .First(i => i.Purpose == PaymentPurpose.BookingPayment && i.Status == PaymentStatus.Pending);
        var f = item.Amount;
        var due = await db.Set<LedgerEntry>().AsNoTracking()
            .Where(e => e.PaymentId == item.Id && e.ReversesEntryId == null && e.Description.StartsWith("L-1"))
            .OrderByDescending(e => e.Id).Select(e => e.JournalId).FirstAsync(ct).ConfigureAwait(false);
        await ledger.ReverseAsync(due, $"L-11 price reduced on {booking.BookingNumber}", ct).ConfigureAwait(false);

        var c = CommissionOn(f, booking.CommissionPercent);
        var commission = await db.Set<Commission>().FirstAsync(x => x.BookingId == booking.Id, ct).ConfigureAwait(false);
        LedgerJournal journal;
        if (fault == FaultParty.Provider)
        {
            var reducedCommission = CommissionOn(f - reduction, booking.CommissionPercent);
            journal = new LedgerJournal($"L-1p reduced price due on {booking.BookingNumber}")
                    { BookingId = booking.Id, PaymentId = item.Id }
                .Debit(CustomerReceivable, f - reduction)
                .Credit(ProviderPayable, f - reduction - reducedCommission, booking.ProviderId)
                .Credit(PlatformCommission, reducedCommission);
            commission.GrossAmount -= reduction;
            commission.CommissionAmount += reducedCommission - c;
        }
        else
        {
            var cd = f == 0 ? 0 : Math.Round(c * reduction / f, 2, MidpointRounding.AwayFromZero);
            journal = new LedgerJournal($"L-1q reduced price due on {booking.BookingNumber}")
                    { BookingId = booking.Id, PaymentId = item.Id }
                .Debit(CustomerReceivable, f - reduction)
                .Debit(PlatformRefundExpense, reduction - cd)
                .Credit(ProviderPayable, f - c, booking.ProviderId)
                .Credit(PlatformCommission, c - cd);
            commission.GrossAmount -= cd;
            commission.CommissionAmount -= cd;
        }

        commission.NetAmount = commission.GrossAmount - commission.CommissionAmount;
        await ledger.PostAsync(journal, ct).ConfigureAwait(false);
        item.Amount = f - reduction;
    }

    internal static CommissionCollection CollectionFor(PaymentMethod method) =>
        method == PaymentMethod.Cash ? CommissionCollection.OwedFromCash : CommissionCollection.DeductedFromOnline;

    internal PaymentGateway? GatewayFor(PaymentMethod method) =>
        method == PaymentMethod.Online ? options.Value.Gateway : null;

    internal Task<List<Payment>> LiveItemsAsync(long bookingId, CancellationToken ct) =>
        db.Set<Payment>().Where(p => p.BookingId == bookingId && LiveStatuses.Contains(p.Status))
            .OrderBy(p => p.Id).ToListAsync(ct);

    /// <summary>
    /// A new Pending item. Its key is the booking, the purpose and which try this is (a Failed item is followed by a
    /// new one), so the same item can never be made twice (unique index).
    /// </summary>
    internal async Task<Payment> NewItemAsync(Booking booking, PaymentPurpose purpose, decimal amount,
        CancellationToken ct)
    {
        var earlier = await db.Set<Payment>().CountAsync(p => p.BookingId == booking.Id && p.Purpose == purpose, ct)
            .ConfigureAwait(false);
        var item = new Payment
        {
            BookingId = booking.Id,
            Purpose = purpose,
            Method = booking.PaymentMethod,
            Gateway = GatewayFor(booking.PaymentMethod),
            Amount = amount,
            Status = PaymentStatus.Pending,
        };
        item.IdempotencyKey = $"{booking.PublicId:N}-{purpose}-{earlier + 1}";
        db.Set<Payment>().Add(item);
        return item;
    }
}
