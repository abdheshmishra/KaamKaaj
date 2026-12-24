using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Trust.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Trust;

/// <summary>
/// Fraud flags for staff (API §10, step 10.4, D-118): the list, a flag with its evidence, notes and history, manual
/// flags, notes and closing. A flag never changes an account, is never shown to the person and never affects ranking
/// (FR-TRS-004); account actions are separate (§7). Notes are kept in the audit log (no notes table, §20).
/// </summary>
public sealed class FraudFlagService(IAppDbContext db, ICurrentUser currentUser, IClock clock, AuditTrail audit,
    Microsoft.Extensions.Options.IOptions<Operations.Settings.RuleOptions> rules)
{
    public const string EntityName = nameof(FraudFlag);

    // ---------- list ----------

    public async Task<AdminFlagList> ListAsync(AdminFlagFilter filter, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var flags = db.Set<FraudFlag>().AsNoTracking();
        if (filter.Status is { } status)
        {
            var value = Enum.Parse<FraudFlagStatus>(status, true);
            flags = flags.Where(f => f.Status == value);
        }

        if (filter.Source is { } source)
        {
            var value = Enum.Parse<FraudFlagSource>(source, true);
            flags = flags.Where(f => f.Source == value);
        }

        if (filter.Severity is { } severity)
        {
            var value = Enum.Parse<FraudFlagSeverity>(severity, true);
            flags = flags.Where(f => f.Severity == value);
        }

        if (!string.IsNullOrEmpty(filter.FlagType))
        {
            flags = flags.Where(f => f.FlagType == filter.FlagType);
        }

        flags = filter.TargetType switch
        {
            "User" => flags.Where(f => f.SubjectUserId != null),
            "Provider" => flags.Where(f => f.ProviderId != null),
            "Booking" => flags.Where(f => f.BookingId != null),
            _ => flags,
        };
        if (filter.From is { } from)
        {
            var start = NepalCalendar.StartOfDayUtc(from);
            flags = flags.Where(f => f.CreatedAt >= start);
        }

        if (filter.To is { } to)
        {
            var end = NepalCalendar.StartOfDayUtc(to.AddDays(1));
            flags = flags.Where(f => f.CreatedAt < end);
        }

        var total = await flags.CountAsync(ct).ConfigureAwait(false);
        var open = await db.Set<FraudFlag>().AsNoTracking().CountAsync(f => f.Status == FraudFlagStatus.Open, ct)
            .ConfigureAwait(false);
        var page = await flags.OrderByDescending(f => f.CreatedAt).ThenByDescending(f => f.Id)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize)
            .ToListAsync(ct).ConfigureAwait(false);
        var targets = await TargetsAsync(page, ct).ConfigureAwait(false);
        var items = page.Select(f => new AdminFlagItem(f.PublicId, targets[f.Id][0], f.Source.ToString(), f.FlagType,
            f.Severity.ToString(), f.Status.ToString(), f.CreatedAt)).ToList();
        return new AdminFlagList(items, filter.Page, filter.PageSize, total, open);
    }

    // ---------- detail ----------

    public async Task<AdminFlagDetail> DetailAsync(Guid flagId, CancellationToken ct)
    {
        var flag = await db.Set<FraudFlag>().AsNoTracking().FirstOrDefaultAsync(f => f.PublicId == flagId, ct)
                       .ConfigureAwait(false)
                   ?? throw AppException.NotFound();
        var targets = (await TargetsAsync([flag], ct).ConfigureAwait(false))[flag.Id];
        string? accountStatus = null;
        if (flag.SubjectUserId is { } userId)
        {
            accountStatus = (await db.Set<User>().AsNoTracking().Where(u => u.Id == userId).Select(u => u.Status)
                .FirstAsync(ct).ConfigureAwait(false)).ToString();
        }
        else if (flag.ProviderId is { } providerId)
        {
            accountStatus = (await db.Set<Provider>().AsNoTracking().Where(p => p.Id == providerId)
                .Select(p => p.Status).FirstAsync(ct).ConfigureAwait(false)).ToString();
        }

        var key = flag.PublicId.ToString();
        var rows = await (from a in db.Set<AuditLog>().AsNoTracking()
                          where a.EntityType == EntityName && a.EntityId == key
                          orderby a.OccurredAt, a.Id
                          select new
                          {
                              a.Action, a.Note, a.OccurredAt,
                              Actor = db.Set<User>().Where(u => u.Id == a.ActorUserId).Select(u => u.FullName ?? u.Email)
                                  .FirstOrDefault(),
                          }).ToListAsync(ct).ConfigureAwait(false);
        var notes = rows.Where(r => r.Action == "fraud-flag.note")
            .Select(r => new AdminFlagNote(r.Note ?? "", r.Actor, r.OccurredAt)).ToList();
        var history = rows.Select(r => new AdminFlagEvent(r.Action, r.Actor, r.Note, r.OccurredAt)).ToList();
        var resolvedBy = flag.ResolvedByUserId is { } by
            ? await db.Set<User>().AsNoTracking().Where(u => u.Id == by).Select(u => u.FullName ?? u.Email)
                .FirstOrDefaultAsync(ct).ConfigureAwait(false)
            : null;
        return new AdminFlagDetail(flag.PublicId, targets, flag.Source.ToString(), flag.FlagType,
            flag.Severity.ToString(), flag.Status.ToString(), flag.Note, flag.CreatedAt, flag.ResolvedAt, resolvedBy,
            accountStatus, await EvidenceAsync(flag, ct).ConfigureAwait(false), notes, history,
            Concurrency.ETag(flag.RowVersion));
    }

    /// <summary>
    /// The records behind a flag: for rule flags the events the rule counted (in its window before the flag), for a
    /// flag on a booking that booking.
    /// </summary>
    private async Task<IReadOnlyList<AdminFlagEvidence>> EvidenceAsync(FraudFlag flag, CancellationToken ct)
    {
        var list = new List<AdminFlagEvidence>();
        var end = flag.CreatedAt.AddMinutes(1);
        if (flag.FlagType == FraudRules.ManyCancellations)
        {
            var bookings = db.Set<Booking>().AsNoTracking().Where(b => b.CancelledAt != null && b.CancelledAt <= end);
            if (flag.SubjectUserId is { } userId)
            {
                var start = flag.CreatedAt.AddDays(-rules.Value.FraudCustomerCancelDays);
                bookings = bookings.Where(b => b.CustomerUserId == userId && b.CancelledByRole == ActorRoles.Customer
                                               && b.CancelledAt >= start);
            }
            else if (flag.ProviderId is { } providerId)
            {
                var start = flag.CreatedAt.AddDays(-rules.Value.FraudProviderCancelDays);
                bookings = bookings.Where(b => b.ProviderId == providerId && FraudRules.ProviderRoles.Contains(b.CancelledByRole!)
                                               && b.CancelledAt >= start);
            }
            else
            {
                bookings = bookings.Where(_ => false);
            }

            list.AddRange((await bookings.OrderBy(b => b.CancelledAt).Select(b => new { b.PublicId, b.BookingNumber, b.CancelledAt })
                    .ToListAsync(ct).ConfigureAwait(false))
                .Select(b => new AdminFlagEvidence("cancellation", b.PublicId, b.BookingNumber, "Booking cancelled", b.CancelledAt!.Value)));
        }
        else if (flag.FlagType == FraudRules.CashMismatch && flag.ProviderId is { } providerId)
        {
            var start = flag.CreatedAt.AddDays(-rules.Value.FraudCashMismatchDays);
            var rows = await (from e in db.Set<ReconciliationException>().AsNoTracking()
                              join p in db.Set<Payment>().AsNoTracking() on e.PaymentId equals p.Id
                              join b in db.Set<Booking>().AsNoTracking() on p.BookingId equals b.Id
                              where e.ExceptionType == ReconciliationExceptionType.CashMismatch && b.ProviderId == providerId
                                    && e.CreatedAt >= start && e.CreatedAt <= end
                              orderby e.CreatedAt
                              select new { b.PublicId, b.BookingNumber, e.CreatedAt, p.Amount, p.CashRecordedAmount, p.CustomerConfirmedAmount })
                .ToListAsync(ct).ConfigureAwait(false);
            list.AddRange(rows.Select(r => new AdminFlagEvidence("cash-mismatch", r.PublicId, r.BookingNumber,
                $"Due {r.Amount:0.##}, worker recorded {r.CashRecordedAmount:0.##}, customer confirmed {r.CustomerConfirmedAmount:0.##}",
                r.CreatedAt)));
        }
        else if (flag.FlagType == FraudRules.OtpFailures && flag.SubjectUserId is { } userId)
        {
            var start = flag.CreatedAt.AddHours(-rules.Value.FraudOtpFailureHours);
            var rows = await db.Set<OtpRequest>().AsNoTracking()
                .Where(o => o.UserId == userId && o.AttemptCount > 0 && o.CreatedAt >= start && o.CreatedAt <= end)
                .OrderBy(o => o.CreatedAt).Select(o => new { o.CreatedAt, o.AttemptCount, o.Purpose })
                .ToListAsync(ct).ConfigureAwait(false);
            list.AddRange(rows.Select(r => new AdminFlagEvidence("otp-failures", null, null,
                $"{r.AttemptCount} wrong attempts on a {r.Purpose} code", r.CreatedAt)));
        }

        if (flag.BookingId is { } bookingId)
        {
            var booking = await db.Set<Booking>().AsNoTracking().Where(b => b.Id == bookingId)
                .Select(b => new { b.PublicId, b.BookingNumber, b.Status, b.CreatedAt }).FirstAsync(ct).ConfigureAwait(false);
            list.Add(new AdminFlagEvidence("booking", booking.PublicId, booking.BookingNumber, $"Booking ({booking.Status})",
                booking.CreatedAt));
        }

        return list;
    }

    // ---------- actions ----------

    public async Task<AdminFlagCreated> CreateAsync(AdminFlagCreateRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var staffId = currentUser.RequireUserId();
        long? userId = null, providerId = null, bookingId = null;
        if (input.SubjectUserId is { } userKey)
        {
            var user = await db.Set<User>().AsNoTracking().FirstOrDefaultAsync(u => u.PublicId == userKey && !u.IsStaff, ct)
                           .ConfigureAwait(false)
                       ?? throw FieldErrors.Invalid("subjectUserId", "NOT_FOUND", "No such person.");
            await AdminPeople.EnsureNotSelfAsync(db, staffId, user, ct).ConfigureAwait(false);
            userId = user.Id;
        }

        if (input.ProviderId is { } providerKey)
        {
            providerId = await db.Set<Provider>().AsNoTracking().Where(p => p.PublicId == providerKey)
                             .Select(p => (long?)p.Id).FirstOrDefaultAsync(ct).ConfigureAwait(false)
                         ?? throw FieldErrors.Invalid("providerId", "NOT_FOUND", "No such provider.");
        }

        if (input.BookingId is { } bookingKey)
        {
            bookingId = await db.Set<Booking>().AsNoTracking().Where(b => b.PublicId == bookingKey)
                            .Select(b => (long?)b.Id).FirstOrDefaultAsync(ct).ConfigureAwait(false)
                        ?? throw FieldErrors.Invalid("bookingId", "NOT_FOUND", "No such booking.");
        }

        var reason = input.Reason!.Text!.Trim();
        var flag = new FraudFlag
        {
            SubjectUserId = userId,
            ProviderId = providerId,
            BookingId = bookingId,
            FlagType = input.FlagType!.Trim(),
            Source = FraudFlagSource.Admin,
            Severity = Enum.Parse<FraudFlagSeverity>(input.Severity!, true),
            Status = FraudFlagStatus.Open,
            Note = reason,
        };
        db.Set<FraudFlag>().Add(flag);
        audit.Add("fraud-flag.create", EntityName, flag.PublicId.ToString(), staffId, currentUser.StaffRole(),
            after: new { flag.FlagType, severity = flag.Severity.ToString(), source = "Admin" }, note: reason);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return new AdminFlagCreated(flag.PublicId, flag.Status.ToString(), flag.Source.ToString());
    }

    public async Task<AdminFlagNoteAdded> AddNoteAsync(Guid flagId, AdminFlagNoteRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var flag = await db.Set<FraudFlag>().AsNoTracking().FirstOrDefaultAsync(f => f.PublicId == flagId, ct)
                       .ConfigureAwait(false)
                   ?? throw AppException.NotFound();
        if (flag.Status != FraudFlagStatus.Open)
        {
            throw Closed();
        }

        var now = clock.UtcNow.UtcDateTime;
        audit.Add("fraud-flag.note", EntityName, flag.PublicId.ToString(), currentUser.RequireUserId(),
            currentUser.StaffRole(), note: input.Body!.Trim());
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return new AdminFlagNoteAdded(now);
    }

    public async Task<AdminFlagClosed> CloseAsync(Guid flagId, string? ifMatch, AdminFlagCloseRequest input,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var flag = await db.Set<FraudFlag>().FirstOrDefaultAsync(f => f.PublicId == flagId, ct).ConfigureAwait(false)
                   ?? throw AppException.NotFound();
        Concurrency.Require(ifMatch, Concurrency.ETag(flag.RowVersion));
        if (flag.Status != FraudFlagStatus.Open)
        {
            throw new AppException(ErrorKind.Conflict, ErrorCodes.AlreadyInState, "This flag is already closed.");
        }

        var now = clock.UtcNow.UtcDateTime;
        var staffId = currentUser.RequireUserId();
        var reason = input.Reason!.Text!.Trim();
        flag.Status = Enum.Parse<FraudFlagStatus>(input.Outcome!, true);
        flag.ResolvedAt = now;
        flag.ResolvedByUserId = staffId;
        audit.Add("fraud-flag.close", EntityName, flag.PublicId.ToString(), staffId, currentUser.StaffRole(),
            before: new { status = "Open" }, after: new { status = flag.Status.ToString() }, note: reason);
        await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);
        return new AdminFlagClosed(flag.Status.ToString(), now);
    }

    private static AppException Closed() =>
        new(ErrorKind.Conflict, "FLAG_CLOSED", "This flag is closed; notes can no longer be added.");

    /// <summary>Each flag's targets, person first, then provider, then booking.</summary>
    private async Task<Dictionary<long, List<AdminFlagTarget>>> TargetsAsync(IReadOnlyList<FraudFlag> flags,
        CancellationToken ct)
    {
        var userIds = flags.Where(f => f.SubjectUserId != null).Select(f => f.SubjectUserId!.Value).Distinct().ToList();
        var providerIds = flags.Where(f => f.ProviderId != null).Select(f => f.ProviderId!.Value).Distinct().ToList();
        var bookingIds = flags.Where(f => f.BookingId != null).Select(f => f.BookingId!.Value).Distinct().ToList();
        var users = await db.Set<User>().AsNoTracking().Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new { u.PublicId, u.FullName }, ct).ConfigureAwait(false);
        var providers = await db.Set<Provider>().AsNoTracking().Where(p => providerIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => new { p.PublicId, p.DisplayName }, ct).ConfigureAwait(false);
        var bookings = await db.Set<Booking>().AsNoTracking().Where(b => bookingIds.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, b => new { b.PublicId, b.BookingNumber }, ct).ConfigureAwait(false);
        return flags.ToDictionary(f => f.Id, f =>
        {
            var list = new List<AdminFlagTarget>();
            if (f.SubjectUserId is { } u)
            {
                list.Add(new AdminFlagTarget("User", users[u].PublicId, AdminBookingService.ShortName(users[u].FullName) ?? "—"));
            }

            if (f.ProviderId is { } p)
            {
                list.Add(new AdminFlagTarget("Provider", providers[p].PublicId, providers[p].DisplayName));
            }

            if (f.BookingId is { } b)
            {
                list.Add(new AdminFlagTarget("Booking", bookings[b].PublicId, bookings[b].BookingNumber));
            }

            return list;
        });
    }
}
