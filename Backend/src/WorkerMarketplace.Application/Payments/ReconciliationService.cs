using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Payments.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Payments;

namespace WorkerMarketplace.Application.Payments;

/// <summary>
/// The daily comparison with the payment company's report (step 9.7, D-111; FR-PAY-012, §11). Each completed
/// payment in the report is matched to an online item the platform marked paid, by the company's transaction id.
/// Differences become <c>pay.ReconciliationExceptions</c> for staff: MissingOnPlatform (the company has a payment the
/// platform never heard of), MissingAtProvider (the platform says paid, the company's report doesn't), AmountMismatch,
/// StatusMismatch (the company completed it, the platform still shows it unpaid). Running a day again adds nothing
/// twice. Each run is kept as an audit row (<c>reconciliation.run</c>), since schema v1.1 has no run table.
/// </summary>
public sealed class ReconciliationService(
    IAppDbContext db,
    IPaymentGateway gateway,
    AuditTrail audit,
    ICurrentUser currentUser,
    IClock clock)
{
    public const string RunAction = "reconciliation.run";
    private static readonly TimeSpan NepalOffset = new(5, 45, 0);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static readonly PaymentStatus[] PaidStatuses =
        [PaymentStatus.Paid, PaymentStatus.PartiallyRefunded, PaymentStatus.Refunded];

    /// <summary>
    /// Compares one Nepal day (today allowed, for a "run now"; never a future day). A report that is not ready yet is
    /// recorded as such and nothing else happens. Throws <see cref="PaymentGatewayUnavailableException"/> when the
    /// company can't be reached.
    /// </summary>
    public async Task<ReconciliationRunSummary> RunAsync(DateOnly day, CancellationToken ct)
    {
        if (day > SlotGrid.NepalDateOf(clock.UtcNow.UtcDateTime))
        {
            throw FieldErrors.Invalid("date", "IN_FUTURE", "That day has not come yet.");
        }

        var report = await gateway.ReportAsync(day, ct).ConfigureAwait(false);
        if (report is null)
        {
            Record(day, reportReceived: false, matched: null, differences: 0);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return await SummaryAsync(day, ct).ConfigureAwait(false);
        }

        var from = day.ToDateTime(TimeOnly.MinValue) - NepalOffset;
        var to = from.AddDays(1);
        var paid = await db.Set<Payment>().AsNoTracking()
            .Where(p => p.Method == PaymentMethod.Online && p.Gateway == gateway.Name && PaidStatuses.Contains(p.Status)
                        && p.PaidAt >= from && p.PaidAt < to)
            .Select(p => new { p.Id, p.Amount }).ToListAsync(ct).ConfigureAwait(false);
        var paidIds = paid.Select(p => p.Id).ToList();
        var references = await ReferencesAsync(paidIds, ct).ConfigureAwait(false);
        var paidByReference = paid.Where(p => references.ContainsKey(p.Id))
            .ToDictionary(p => references[p.Id], StringComparer.Ordinal);

        var matched = 0;
        var differences = new List<ReconciliationException>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in report.Lines.Where(l => l.Status == "Completed"))
        {
            seen.Add(line.TransactionId);
            if (paidByReference.TryGetValue(line.TransactionId, out var item))
            {
                if (item.Amount == line.Amount)
                {
                    matched++;
                }
                else
                {
                    differences.Add(New(day, line.TransactionId, item.Id, ReconciliationExceptionType.AmountMismatch,
                        item.Amount, line.Amount));
                }

                continue;
            }

            var other = await FindPaymentAsync(line, ct).ConfigureAwait(false);
            if (other is null)
            {
                differences.Add(New(day, line.TransactionId, null, ReconciliationExceptionType.MissingOnPlatform, null,
                    line.Amount));
            }
            else if (PaidStatuses.Contains(other.Status))
            {
                matched++; // paid on the platform on another day (around midnight): the same payment
            }
            else
            {
                differences.Add(New(day, line.TransactionId, other.Id, ReconciliationExceptionType.StatusMismatch,
                    other.Amount, line.Amount));
            }
        }

        foreach (var (reference, item) in paidByReference.Where(p => !seen.Contains(p.Key)))
        {
            differences.Add(New(day, reference, item.Id, ReconciliationExceptionType.MissingAtProvider, item.Amount, null));
        }

        foreach (var difference in differences)
        {
            // One exception per payment (or per company reference when the platform has no payment), ever.
            var known = difference.PaymentId is { } paymentId
                ? await db.Set<ReconciliationException>().AnyAsync(e => e.PaymentId == paymentId, ct).ConfigureAwait(false)
                : await db.Set<ReconciliationException>().AnyAsync(e => e.Gateway == gateway.Name
                    && e.GatewayReference == difference.GatewayReference && e.PaymentId == null, ct).ConfigureAwait(false);
            if (!known)
            {
                db.Set<ReconciliationException>().Add(difference);
            }
        }

        Record(day, reportReceived: true, matched, differences.Count);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return await SummaryAsync(day, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Days in the look-back window still to compare: never compared with a report, or compared only before the day
    /// had ended (a "run now" during the day).
    /// </summary>
    public async Task<IReadOnlyList<DateOnly>> DaysToRunAsync(int lookBackDays, CancellationToken ct)
    {
        var today = SlotGrid.NepalDateOf(clock.UtcNow.UtcDateTime);
        var days = Enumerable.Range(1, lookBackDays).Select(i => today.AddDays(-i)).Reverse().ToList();
        var keys = days.Select(Key).ToList();
        var runs = await db.Set<AuditLog>().AsNoTracking()
            .Where(a => a.Action == RunAction && keys.Contains(a.EntityId))
            .Select(a => new { a.EntityId, a.OccurredAt, a.AfterJson }).ToListAsync(ct).ConfigureAwait(false);
        return days.Where(day =>
        {
            var dayEnd = day.ToDateTime(TimeOnly.MinValue).AddDays(1) - NepalOffset;
            return !runs.Any(r => r.EntityId == Key(day) && r.OccurredAt >= dayEnd
                                  && Read(r.AfterJson)?.ReportReceived == true);
        }).ToList();
    }

    /// <summary>The exceptions list for staff, with the run summary of the chosen (or latest) day.</summary>
    public async Task<ReconciliationList> ListAsync(DateOnly? date, IReadOnlyList<ReconciliationStatus> statuses,
        IReadOnlyList<ReconciliationExceptionType> types, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Set<ReconciliationException>().AsNoTracking()
            .Where(e => (date == null || e.RunDate == date) && (statuses.Count == 0 || statuses.Contains(e.Status))
                        && (types.Count == 0 || types.Contains(e.ExceptionType)));
        var total = await query.CountAsync(ct).ConfigureAwait(false);
        var rows = await (from e in query
                          join p in db.Set<Payment>() on e.PaymentId equals p.Id into payments
                          from p in payments.DefaultIfEmpty()
                          join b in db.Set<Booking>() on p.BookingId equals b.Id into bookings
                          from b in bookings.DefaultIfEmpty()
                          orderby e.Id
                          select new { Exception = e, PaymentPublicId = (Guid?)p.PublicId, BookingNumber = b.BookingNumber })
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct).ConfigureAwait(false);
        var now = clock.UtcNow.UtcDateTime;
        var items = rows.Select(r =>
        {
            var e = r.Exception;
            return new ReconciliationItem(e.PublicId, e.ExceptionType.ToString(), e.RunDate, r.PaymentPublicId,
                r.BookingNumber, e.GatewayReference, e.PlatformAmount, e.GatewayAmount,
                e.PlatformAmount is { } platform && e.GatewayAmount is { } company ? company - platform : null,
                (int)Math.Max(0, (now - e.CreatedAt).TotalMinutes), e.Status.ToString(), e.ResolutionNote, ETag(e));
        }).ToList();

        var runDay = date ?? await db.Set<AuditLog>().AsNoTracking().Where(a => a.Action == RunAction)
            .OrderByDescending(a => a.Id).Select(a => a.EntityId).FirstOrDefaultAsync(ct).ConfigureAwait(false) switch
        {
            null => (DateOnly?)null,
            var key => DateOnly.ParseExact(key, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
        };
        return new ReconciliationList(runDay is { } d ? await SummaryAsync(d, ct).ConfigureAwait(false) : null, items,
            page, pageSize, total);
    }

    /// <summary>
    /// The exception's version for If-Match (the table has no row version in schema v1.1): its status and last change.
    /// </summary>
    internal static string ETag(ReconciliationException e) =>
        Concurrency.ETag(Encoding.UTF8.GetBytes(FormattableString.Invariant(
            $"{e.Status}:{(e.UpdatedAt ?? e.CreatedAt).Ticks}:{e.Id}")));

    private async Task<ReconciliationRunSummary> SummaryAsync(DateOnly day, CancellationToken ct)
    {
        var key = Key(day);
        var last = await db.Set<AuditLog>().AsNoTracking().Where(a => a.Action == RunAction && a.EntityId == key)
            .OrderByDescending(a => a.Id).Select(a => a.AfterJson).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        var run = Read(last);
        var exceptions = await db.Set<ReconciliationException>().AsNoTracking()
            .CountAsync(e => e.RunDate == day && e.ExceptionType != ReconciliationExceptionType.CashMismatch, ct)
            .ConfigureAwait(false);
        return new ReconciliationRunSummary(day, gateway.Name.ToString(), run?.ReportReceived ?? false, run?.Matched,
            exceptions);
    }

    private void Record(DateOnly day, bool reportReceived, int? matched, int differences) =>
        audit.Add(RunAction, "ReconciliationRun", Key(day), currentUser.UserId, currentUser.Role ?? "System",
            after: new RunRecord(reportReceived, matched, differences));

    /// <summary>The company's transaction id of each paid item (from its verify or callback rows).</summary>
    private async Task<Dictionary<long, string>> ReferencesAsync(List<long> paymentIds, CancellationToken ct)
    {
        var rows = await db.Set<PaymentTransaction>().AsNoTracking()
            .Where(t => paymentIds.Contains(t.PaymentId) && t.GatewayReference != null
                        && (t.Kind == PaymentTransactionKind.Verify || t.Kind == PaymentTransactionKind.Callback))
            .OrderBy(t => t.Id).Select(t => new { t.PaymentId, t.GatewayReference }).ToListAsync(ct).ConfigureAwait(false);
        return rows.GroupBy(r => r.PaymentId).ToDictionary(g => g.Key, g => g.First().GatewayReference!);
    }

    /// <summary>A report line the platform did not mark paid that day: by transaction id, else by checkout id.</summary>
    private async Task<Payment?> FindPaymentAsync(GatewayReportLine line, CancellationToken ct)
    {
        var byReference = await db.Set<PaymentTransaction>().AsNoTracking()
            .Where(t => t.Gateway == gateway.Name && t.GatewayReference == line.TransactionId
                        && (t.Kind == PaymentTransactionKind.Verify || t.Kind == PaymentTransactionKind.Callback))
            .Select(t => (long?)t.PaymentId).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (byReference is null && line.CheckoutId is { } checkout)
        {
            byReference = await db.Set<PaymentTransaction>().AsNoTracking()
                .Where(t => t.Gateway == gateway.Name && t.Kind == PaymentTransactionKind.Initiate
                            && t.PayloadJson != null && t.PayloadJson.Contains(checkout))
                .Select(t => (long?)t.PaymentId).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        }

        return byReference is { } id
            ? await db.Set<Payment>().AsNoTracking().FirstAsync(p => p.Id == id, ct).ConfigureAwait(false)
            : null;
    }

    private ReconciliationException New(DateOnly day, string reference, long? paymentId, ReconciliationExceptionType type,
        decimal? platformAmount, decimal? companyAmount) => new()
    {
        RunDate = day,
        Gateway = gateway.Name,
        GatewayReference = reference.Length > 100 ? reference[..100] : reference,
        PaymentId = paymentId,
        ExceptionType = type,
        PlatformAmount = platformAmount,
        GatewayAmount = companyAmount,
        Status = ReconciliationStatus.Open,
    };

    private static string Key(DateOnly day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static RunRecord? Read(string? json) => json is null ? null : JsonSerializer.Deserialize<RunRecord>(json, Json);

    private sealed record RunRecord(bool ReportReceived, int? Matched, int Differences);
}
