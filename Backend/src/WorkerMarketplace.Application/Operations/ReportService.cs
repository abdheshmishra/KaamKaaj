using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Operations;

public sealed record ReportFilter(DateOnly From, DateOnly To, int? CategoryId, int? WardId, int? MunicipalityId,
    ProviderType? ProviderType);

/// <summary>A report: totals, rows (one per day, or per provider) and notes. Columns give the row order for CSV.</summary>
public sealed record ReportResult(string Report, string From, string To, IReadOnlyDictionary<string, object?> Summary,
    IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows, IReadOnlyList<string> Notes);

/// <summary>
/// Admin reports (API §13, FR-ADM-008, step 10.5, D-119). Totals only: no phones, addresses or per-person lists;
/// product events are counted, never listed. Days are Nepal days. The CSV is the same rows.
/// </summary>
public sealed class ReportService(IAppDbContext db, ICurrentUser currentUser, AuditTrail audit)
{
    public static readonly IReadOnlyList<string> Reports =
    [
        "bookings", "revenue-commission", "cash-vs-online", "refunds", "payouts-settlements", "provider-performance",
        "pilot-metrics",
    ];

    /// <summary>The internal number of a category given by its public id (the one catalog responses show), or null.</summary>
    public Task<int?> CategoryIdAsync(Guid categoryPublicId, CancellationToken ct) =>
        db.Set<ServiceCategory>().AsNoTracking().Where(c => c.PublicId == categoryPublicId)
            .Select(c => (int?)c.Id).FirstOrDefaultAsync(ct);

    public async Task<ReportResult> RunAsync(string report, ReportFilter filter, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var start = NepalCalendar.StartOfDayUtc(filter.From);
        var end = NepalCalendar.StartOfDayUtc(filter.To.AddDays(1));
        return report switch
        {
            "bookings" => await BookingsAsync(filter, start, end, ct).ConfigureAwait(false),
            "revenue-commission" => await RevenueAsync(filter, start, end, ct).ConfigureAwait(false),
            "cash-vs-online" => await CashVsOnlineAsync(filter, start, end, ct).ConfigureAwait(false),
            "refunds" => await RefundsAsync(filter, start, end, ct).ConfigureAwait(false),
            "payouts-settlements" => await PayoutsAsync(filter, start, end, ct).ConfigureAwait(false),
            "provider-performance" => await ProvidersAsync(filter, start, end, ct).ConfigureAwait(false),
            "pilot-metrics" => await PilotAsync(filter, start, end, ct).ConfigureAwait(false),
            _ => throw AppException.NotFound(),
        };
    }

    /// <summary>The report as CSV (UTF-8), writing the <c>report.export</c> audit row.</summary>
    public async Task<(string FileName, byte[] Content)> ExportAsync(string report, ReportFilter filter, CancellationToken ct)
    {
        var result = await RunAsync(report, filter, ct).ConfigureAwait(false);
        var csv = new StringBuilder();
        csv.AppendLine(string.Join(',', result.Columns.Select(Cell)));
        foreach (var row in result.Rows)
        {
            csv.AppendLine(string.Join(',', result.Columns.Select(c => Cell(row.GetValueOrDefault(c)))));
        }

        await audit.RecordNowAsync("report.export", "Report", report, currentUser.RequireUserId(), currentUser.StaffRole(),
            new { result.From, result.To, filter.CategoryId, filter.WardId, filter.MunicipalityId, providerType = filter.ProviderType?.ToString(), rows = result.Rows.Count },
            ct).ConfigureAwait(false);
        return ($"{report}_{result.From}_{result.To}.csv", [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv.ToString())]);
    }

    // ---------- reports ----------

    private async Task<ReportResult> BookingsAsync(ReportFilter filter, DateTime start, DateTime end, CancellationToken ct)
    {
        var rows = await Filtered(filter)
            .Where(b => (b.CreatedAt >= start && b.CreatedAt < end) || (b.CompletedAt >= start && b.CompletedAt < end)
                        || (b.CancelledAt >= start && b.CancelledAt < end))
            .Select(b => new { b.CreatedAt, b.CompletedAt, b.CancelledAt, b.Status, b.FinalAmount })
            .ToListAsync(ct).ConfigureAwait(false);
        bool In(DateTime? at) => at >= start && at < end;
        var days = Days(filter).Select(day => Row(
            ("date", Text(day)),
            ("created", rows.Count(r => In(r.CreatedAt) && DayOf(r.CreatedAt) == day)),
            ("completed", rows.Count(r => r.Status == BookingStatus.Completed && In(r.CompletedAt) && DayOf(r.CompletedAt!.Value) == day)),
            ("cancelled", rows.Count(r => r.Status == BookingStatus.Cancelled && In(r.CancelledAt) && DayOf(r.CancelledAt!.Value) == day)),
            ("completedAmount", rows.Where(r => r.Status == BookingStatus.Completed && In(r.CompletedAt) && DayOf(r.CompletedAt!.Value) == day)
                .Sum(r => r.FinalAmount ?? 0)))).ToList();
        return Result("bookings", filter, Summary(days, "created", "completed", "cancelled", "completedAmount"),
            ["date", "created", "completed", "cancelled", "completedAmount"], days,
            ["Created counts bookings made that day; completed and cancelled count bookings in that state now, by the day it happened."]);
    }

    private async Task<ReportResult> RevenueAsync(ReportFilter filter, DateTime start, DateTime end, CancellationToken ct)
    {
        var bookings = Filtered(filter).Select(b => b.Id);
        var lines = await (from e in db.Set<LedgerEntry>().AsNoTracking()
                           join a in db.Set<LedgerAccount>().AsNoTracking() on e.AccountId equals a.Id
                           where a.AccountType == LedgerAccountType.PlatformCommission && e.PostedAt >= start && e.PostedAt < end
                                 && (e.BookingId == null || bookings.Contains(e.BookingId.Value))
                           select new { e.PostedAt, e.Debit, e.Credit }).ToListAsync(ct).ConfigureAwait(false);
        var gross = await (from c in db.Set<Commission>().AsNoTracking()
                           where bookings.Contains(c.BookingId) && c.CreatedAt >= start && c.CreatedAt < end
                           select new { c.CreatedAt, c.GrossAmount, c.NetAmount }).ToListAsync(ct).ConfigureAwait(false);
        var days = Days(filter).Select(day => Row(
            ("date", Text(day)),
            ("commissionEarned", lines.Where(l => DayOf(l.PostedAt) == day).Sum(l => l.Credit - l.Debit)),
            ("jobValue", gross.Where(g => DayOf(g.CreatedAt) == day).Sum(g => g.GrossAmount)),
            ("providerShare", gross.Where(g => DayOf(g.CreatedAt) == day).Sum(g => g.NetAmount)))).ToList();
        return Result("revenue-commission", filter, Summary(days, "commissionEarned", "jobValue", "providerShare"),
            ["date", "commissionEarned", "jobValue", "providerShare"], days,
            ["Commission earned is the platform commission account in the ledger (credits less reversals) for that day."]);
    }

    private async Task<ReportResult> CashVsOnlineAsync(ReportFilter filter, DateTime start, DateTime end, CancellationToken ct)
    {
        var rows = await Filtered(filter)
            .Where(b => b.Status == BookingStatus.Completed && b.CompletedAt >= start && b.CompletedAt < end)
            .Select(b => new { b.CompletedAt, b.PaymentMethod, b.FinalAmount }).ToListAsync(ct).ConfigureAwait(false);
        var days = Days(filter).Select(day =>
        {
            var on = rows.Where(r => DayOf(r.CompletedAt!.Value) == day).ToList();
            return Row(("date", Text(day)),
                ("cashBookings", on.Count(r => r.PaymentMethod == PaymentMethod.Cash)),
                ("cashAmount", on.Where(r => r.PaymentMethod == PaymentMethod.Cash).Sum(r => r.FinalAmount ?? 0)),
                ("onlineBookings", on.Count(r => r.PaymentMethod == PaymentMethod.Online)),
                ("onlineAmount", on.Where(r => r.PaymentMethod == PaymentMethod.Online).Sum(r => r.FinalAmount ?? 0)));
        }).ToList();
        return Result("cash-vs-online", filter, Summary(days, "cashBookings", "cashAmount", "onlineBookings", "onlineAmount"),
            ["date", "cashBookings", "cashAmount", "onlineBookings", "onlineAmount"], days, ["Completed bookings, by how the customer chose to pay."]);
    }

    private async Task<ReportResult> RefundsAsync(ReportFilter filter, DateTime start, DateTime end, CancellationToken ct)
    {
        var bookings = Filtered(filter).Select(b => b.Id);
        var rows = await db.Set<Refund>().AsNoTracking()
            .Where(r => bookings.Contains(r.BookingId) && r.CreatedAt >= start && r.CreatedAt < end)
            .Select(r => new { r.CreatedAt, r.Amount, r.Status, r.FaultParty }).ToListAsync(ct).ConfigureAwait(false);
        var days = Days(filter).Select(day =>
        {
            var on = rows.Where(r => DayOf(r.CreatedAt) == day).ToList();
            return Row(("date", Text(day)),
                ("requested", on.Count),
                ("requestedAmount", on.Sum(r => r.Amount)),
                ("approvedOrDone", on.Count(r => r.Status is RefundStatus.Approved or RefundStatus.Processed)),
                ("approvedAmount", on.Where(r => r.Status is RefundStatus.Approved or RefundStatus.Processed).Sum(r => r.Amount)),
                ("providerFault", on.Count(r => r.FaultParty == FaultParty.Provider)),
                ("platformFault", on.Count(r => r.FaultParty == FaultParty.Platform)));
        }).ToList();
        return Result("refunds", filter, Summary(days, "requested", "requestedAmount", "approvedOrDone", "approvedAmount", "providerFault", "platformFault"),
            ["date", "requested", "requestedAmount", "approvedOrDone", "approvedAmount", "providerFault", "platformFault"], days,
            ["Refunds by the day they were asked for, with their state now."]);
    }

    private async Task<ReportResult> PayoutsAsync(ReportFilter filter, DateTime start, DateTime end, CancellationToken ct)
    {
        var providers = ProvidersOf(filter);
        var paid = await db.Set<Payout>().AsNoTracking()
            .Where(p => p.Status == PayoutStatus.Paid && p.PaidAt >= start && p.PaidAt < end && providers.Contains(p.ProviderId))
            .Select(p => new { p.PaidAt, p.Amount, p.CashCommissionDeducted, p.RefundRecoveryDeducted }).ToListAsync(ct).ConfigureAwait(false);
        var settled = await db.Set<CashCommissionSettlement>().AsNoTracking()
            .Where(s => s.RecordedAt >= start && s.RecordedAt < end && providers.Contains(s.ProviderId))
            .Select(s => new { s.RecordedAt, s.Amount }).ToListAsync(ct).ConfigureAwait(false);
        var days = Days(filter).Select(day => Row(("date", Text(day)),
            ("payoutsPaid", paid.Count(p => DayOf(p.PaidAt!.Value) == day)),
            ("payoutAmount", paid.Where(p => DayOf(p.PaidAt!.Value) == day).Sum(p => p.Amount)),
            ("cashCommissionDeducted", paid.Where(p => DayOf(p.PaidAt!.Value) == day).Sum(p => p.CashCommissionDeducted)),
            ("refundRecoveryDeducted", paid.Where(p => DayOf(p.PaidAt!.Value) == day).Sum(p => p.RefundRecoveryDeducted)),
            ("cashCommissionSettled", settled.Where(s => DayOf(s.RecordedAt) == day).Sum(s => s.Amount)))).ToList();
        return Result("payouts-settlements", filter,
            Summary(days, "payoutsPaid", "payoutAmount", "cashCommissionDeducted", "refundRecoveryDeducted", "cashCommissionSettled"),
            ["date", "payoutsPaid", "payoutAmount", "cashCommissionDeducted", "refundRecoveryDeducted", "cashCommissionSettled"], days, []);
    }

    private async Task<ReportResult> ProvidersAsync(ReportFilter filter, DateTime start, DateTime end, CancellationToken ct)
    {
        var bookings = await Filtered(filter)
            .Where(b => (b.CompletedAt >= start && b.CompletedAt < end) || (b.CancelledAt >= start && b.CancelledAt < end)
                        || (b.CreatedAt >= start && b.CreatedAt < end))
            .Select(b => new { b.Id, b.ProviderId, b.Status, b.CreatedAt, b.CompletedAt, b.CancelledAt, b.CancelledByRole, b.FinalAmount })
            .ToListAsync(ct).ConfigureAwait(false);
        var ids = bookings.Select(b => b.ProviderId).Distinct().ToList();
        var providers = await db.Set<Provider>().AsNoTracking().Where(p => ids.Contains(p.Id))
            .Select(p => new { p.Id, p.DisplayName, p.Type, p.RatingAverage, p.RatingCount }).ToListAsync(ct).ConfigureAwait(false);
        var reviews = await db.Set<Review>().AsNoTracking()
            .Where(r => ids.Contains(r.ProviderId) && r.HiddenAt == null && r.CreatedAt >= start && r.CreatedAt < end)
            .Select(r => new { r.ProviderId, r.Rating }).ToListAsync(ct).ConfigureAwait(false);
        var bookingIds = bookings.Select(b => b.Id).ToList();
        var disputes = await db.Set<SupportCase>().AsNoTracking()
            .Where(c => c.Type == CaseType.Dispute && c.BookingId != null && bookingIds.Contains(c.BookingId.Value))
            .Select(c => c.BookingId!.Value).ToListAsync(ct).ConfigureAwait(false);
        bool In(DateTime? at) => at >= start && at < end;
        var rows = providers.OrderBy(p => p.DisplayName).Select(p =>
        {
            var mine = bookings.Where(b => b.ProviderId == p.Id).ToList();
            var ratings = reviews.Where(r => r.ProviderId == p.Id).ToList();
            return Row(("provider", p.DisplayName), ("providerType", p.Type.ToString()),
                ("requests", mine.Count(b => In(b.CreatedAt))),
                ("completed", mine.Count(b => b.Status == BookingStatus.Completed && In(b.CompletedAt))),
                ("completedAmount", mine.Where(b => b.Status == BookingStatus.Completed && In(b.CompletedAt)).Sum(b => b.FinalAmount ?? 0)),
                ("cancelledByProvider", mine.Count(b => b.Status == BookingStatus.Cancelled && In(b.CancelledAt)
                                                        && b.CancelledByRole is ActorRoles.Provider or ActorRoles.CompanyAdmin or ActorRoles.Member)),
                ("disputes", mine.Count(b => disputes.Contains(b.Id))),
                ("reviewsInRange", ratings.Count),
                ("averageRatingInRange", ratings.Count == 0 ? null : (object)Math.Round(ratings.Average(r => (decimal)r.Rating), 2)),
                ("ratingOverall", p.RatingAverage));
        }).ToList<IReadOnlyDictionary<string, object?>>();
        var summary = new Dictionary<string, object?>
        {
            ["providers"] = rows.Count,
            ["completed"] = rows.Sum(r => (int)r["completed"]!),
            ["completedAmount"] = rows.Sum(r => (decimal)r["completedAmount"]!),
        };
        return Result("provider-performance", filter, summary,
            ["provider", "providerType", "requests", "completed", "completedAmount", "cancelledByProvider", "disputes", "reviewsInRange", "averageRatingInRange", "ratingOverall"],
            rows, ["One row per provider with bookings in the range; provider names only, no contact details."]);
    }

    private async Task<ReportResult> PilotAsync(ReportFilter filter, DateTime start, DateTime end, CancellationToken ct)
    {
        var events = await db.Set<ProductEvent>().AsNoTracking().Where(e => e.OccurredAt >= start && e.OccurredAt < end)
            .Select(e => new { e.OccurredAt, e.EventType }).ToListAsync(ct).ConfigureAwait(false);
        var completed = await Filtered(filter).Where(b => b.Status == BookingStatus.Completed && b.CompletedAt >= start && b.CompletedAt < end)
            .Select(b => b.CompletedAt!.Value).ToListAsync(ct).ConfigureAwait(false);
        var first = await db.Set<ProductEvent>().AsNoTracking().MinAsync(e => (DateTime?)e.OccurredAt, ct).ConfigureAwait(false);
        var days = Days(filter).Select(day => Row(
            [("date", (object?)Text(day)),
             .. ProductEventTypes.All.Select(t => (Name(t), (object?)events.Count(e => e.EventType == t && DayOf(e.OccurredAt) == day))),
             ("bookingsCompleted", completed.Count(c => DayOf(c) == day))])).ToList();
        string[] columns = ["date", .. ProductEventTypes.All.Select(Name), "bookingsCompleted"];
        var summary = Summary(days, [.. columns.Skip(1)]);
        var searches = Convert.ToDecimal(summary["searches"], CultureInfo.InvariantCulture);
        var submitted = Convert.ToDecimal(summary["bookingsSubmitted"], CultureInfo.InvariantCulture);
        summary["searchToBookingPercent"] = searches == 0 ? null : Math.Round(submitted * 100 / searches, 1);
        var notes = new List<string> { "Events are counted, never listed per person (no third-party trackers)." };
        notes.Add(first is { } at
            ? $"Counts start from the date product events were enabled ({Text(DayOf(at))})."
            : "No product events recorded yet.");
        notes.Add("Area, category and provider filters apply to completed bookings only.");
        return Result("pilot-metrics", filter, summary, columns, days, notes);
    }

    // ---------- helpers ----------

    private IQueryable<Booking> Filtered(ReportFilter filter)
    {
        var bookings = db.Set<Booking>().AsNoTracking();
        if (filter.CategoryId is { } category)
        {
            bookings = bookings.Where(b => db.Set<Service>().Any(s => s.Id == b.ServiceId && s.CategoryId == category));
        }

        if (filter.WardId is { } ward)
        {
            bookings = bookings.Where(b => b.WardId == ward);
        }

        if (filter.MunicipalityId is { } municipality)
        {
            bookings = bookings.Where(b => db.Set<Ward>().Any(w => w.Id == b.WardId && w.MunicipalityId == municipality));
        }

        if (filter.ProviderType is { } type)
        {
            bookings = bookings.Where(b => db.Set<Provider>().Any(p => p.Id == b.ProviderId && p.Type == type));
        }

        return bookings;
    }

    private IQueryable<long> ProvidersOf(ReportFilter filter) =>
        filter.ProviderType is { } type
            ? db.Set<Provider>().Where(p => p.Type == type).Select(p => p.Id)
            : db.Set<Provider>().Select(p => p.Id);

    private static IEnumerable<DateOnly> Days(ReportFilter filter)
    {
        for (var day = filter.From; day <= filter.To; day = day.AddDays(1))
        {
            yield return day;
        }
    }

    private static DateOnly DayOf(DateTime utc) => DateOnly.FromDateTime(SlotGrid.ToNepal(utc));

    private static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Name(string eventType) => eventType switch
    {
        "search" => "searches",
        "provider-viewed" => "providerViews",
        "booking-started" => "bookingsStarted",
        "booking-submitted" => "bookingsSubmitted",
        "quote-request-started" => "quoteRequestsStarted",
        "quote-request-submitted" => "quoteRequestsSubmitted",
        _ => eventType,
    };

    private static Dictionary<string, object?> Row(params (string Name, object? Value)[] cells) =>
        cells.ToDictionary(c => c.Name, c => c.Value, StringComparer.Ordinal);

    private static Dictionary<string, object?> Summary(IReadOnlyList<IReadOnlyDictionary<string, object?>> rows, params string[] columns) =>
        columns.ToDictionary(c => c, c => (object?)rows.Sum(r => Convert.ToDecimal(r[c] ?? 0m, CultureInfo.InvariantCulture)), StringComparer.Ordinal);

    private static ReportResult Result(string report, ReportFilter filter, IReadOnlyDictionary<string, object?> summary,
        IReadOnlyList<string> columns, IReadOnlyList<IReadOnlyDictionary<string, object?>> rows, IReadOnlyList<string> notes) =>
        new(report, Text(filter.From), Text(filter.To), summary, columns, rows, notes);

    private static string Cell(object? value)
    {
        var text = value switch
        {
            null => "",
            decimal d => d.ToString("0.##", CultureInfo.InvariantCulture),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? "",
        };

        // Stop spreadsheet formulas, and quote when needed.
        if (text.Length > 0 && "=+-@".Contains(text[0], StringComparison.Ordinal) && value is string)
        {
            text = "'" + text;
        }

        return text.Contains(',', StringComparison.Ordinal) || text.Contains('"', StringComparison.Ordinal) || text.Contains('\n', StringComparison.Ordinal)
            ? "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : text;
    }
}
