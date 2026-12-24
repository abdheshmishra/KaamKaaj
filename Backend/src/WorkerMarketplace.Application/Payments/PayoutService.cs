using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Payments.Contracts;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;
using static WorkerMarketplace.Core.Payments.LedgerAccountType;

namespace WorkerMarketplace.Application.Payments;

/// <summary>
/// Weekly payouts (step 9.6, D-110; API_PAYMENTS_ADMIN_SUPPORT §12): a Friday–Thursday run is prepared as a Draft
/// from the ledger, approved, each line's transfer (made outside the platform) is recorded, failed lines carry over,
/// and the run is closed. Recording a transfer posts L-8 (cash commission taken from it, with a settlement row) and
/// L-9 per booking, so the provider's earnings show which bookings were paid. Lines are held for open disputes,
/// accounts under review or no account.
/// </summary>
public sealed class PayoutService(
    IAppDbContext db,
    PayoutMath math,
    Ledger ledger,
    ILedgerAccounts accounts,
    AuditTrail audit,
    ICurrentUser currentUser,
    IClock clock)
{
    public const string RunExists = "PAYOUT_RUN_EXISTS";
    public const string PeriodInvalid = "PAYOUT_PERIOD_INVALID";
    public const string TotalChanged = "TOTAL_CHANGED";
    public const string LinesPending = "LINES_PENDING";
    public const string AccountUnderReview = "PAYOUT_ACCOUNT_UNDER_REVIEW";

    public async Task<PayoutRunCreated> CreateRunAsync(PayoutRunInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var start = input.PeriodStart!.Value;
        var end = input.PeriodEnd!.Value;
        if (start.DayOfWeek != DayOfWeek.Friday || end != start.AddDays(6)
            || end >= SlotGrid.NepalDateOf(clock.UtcNow.UtcDateTime))
        {
            throw new AppException(ErrorKind.BusinessRule, PeriodInvalid,
                "Choose a Friday to Thursday week that has already ended.");
        }

        if (await db.Set<PayoutRun>().AnyAsync(r => r.PeriodStart == start && r.Status != PayoutRunStatus.Cancelled, ct)
                .ConfigureAwait(false))
        {
            throw new AppException(ErrorKind.Conflict, RunExists, "This week already has a payout run.");
        }

        var run = new PayoutRun { PeriodStart = start, PeriodEnd = end, Status = PayoutRunStatus.Draft };
        var lines = new List<Payout>();
        foreach (var providerId in await math.ProvidersWithMoneyAsync(ct).ConfigureAwait(false))
        {
            var position = await math.PositionAsync(providerId, end, ct).ConfigureAwait(false);
            if (position.Payable == 0 && position.HeldForDispute == 0)
            {
                continue;
            }

            var (accountId, hold) = await math.AccountFor(providerId, ct).ConfigureAwait(false);
            var onlyDisputed = position.Payable == 0;
            lines.Add(new Payout
            {
                ProviderId = providerId,
                PayoutAccountId = accountId,
                GrossPayable = onlyDisputed ? position.HeldForDispute : position.Payable,
                CashCommissionDeducted = onlyDisputed ? 0 : position.CashDeduction,
                RefundRecoveryDeducted = onlyDisputed ? 0 : position.RecoveryDeduction,
                Amount = onlyDisputed ? position.HeldForDispute : position.Amount,
                Status = onlyDisputed || hold is not null ? PayoutStatus.Held : PayoutStatus.Pending,
            });
        }

        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            db.Set<PayoutRun>().Add(run);
            await db.SaveChangesAsync(token).ConfigureAwait(false);
            foreach (var line in lines)
            {
                line.PayoutRunId = run.Id;
            }

            db.Set<Payout>().AddRange(lines);
            audit.Add("payout-run.create", nameof(PayoutRun), run.PublicId.ToString(), currentUser.UserId,
                currentUser.Role ?? "Staff", after: new { run.PeriodStart, run.PeriodEnd, Lines = lines.Count });
            await db.SaveChangesAsync(token).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        return new PayoutRunCreated(run.PublicId, run.Status.ToString(), end.AddDays(1), lines.Count,
            lines.Count(l => l.Status == PayoutStatus.Held), Total(lines));
    }

    public async Task<PayoutRunList> RunsAsync(PayoutRunStatus? status, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Set<PayoutRun>().AsNoTracking().Where(r => status == null || r.Status == status);
        var total = await query.CountAsync(ct).ConfigureAwait(false);
        var runs = await query.OrderByDescending(r => r.PeriodStart).Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct).ConfigureAwait(false);
        var ids = runs.Select(r => r.Id).ToList();
        var lines = await db.Set<Payout>().AsNoTracking().Where(p => ids.Contains(p.PayoutRunId)).ToListAsync(ct)
            .ConfigureAwait(false);
        return new PayoutRunList(runs.Select(r =>
        {
            var mine = lines.Where(l => l.PayoutRunId == r.Id).ToList();
            return new PayoutRunListItem(r.PublicId, r.PeriodStart, r.PeriodEnd, r.PeriodEnd.AddDays(1),
                r.Status.ToString(), mine.Count, Total(mine), mine.Count(l => l.Status == PayoutStatus.Held),
                r.ApprovedAt is { } at ? DateTime.SpecifyKind(at, DateTimeKind.Utc) : null);
        }).ToList(), page, pageSize, total);
    }

    public async Task<PayoutRunDetail> RunAsync(Guid runId, CancellationToken ct)
    {
        var run = await FindRunAsync(runId, ct).ConfigureAwait(false);
        var lines = await db.Set<Payout>().AsNoTracking().Where(p => p.PayoutRunId == run.Id).OrderBy(p => p.Id)
            .ToListAsync(ct).ConfigureAwait(false);
        var providerIds = lines.Select(l => l.ProviderId).ToList();
        var providers = await db.Set<Provider>().AsNoTracking().Where(p => providerIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct).ConfigureAwait(false);
        var accountIds = lines.Select(l => l.PayoutAccountId).OfType<long>().ToList();
        var payoutAccounts = await db.Set<PayoutAccount>().AsNoTracking().Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, ct).ConfigureAwait(false);
        return new PayoutRunDetail(run.PublicId, run.Status.ToString(), run.PeriodStart, run.PeriodEnd,
            run.PeriodEnd.AddDays(1), Total(lines), lines.Select(l =>
            {
                var provider = providers[l.ProviderId];
                var account = l.PayoutAccountId is { } id ? payoutAccounts.GetValueOrDefault(id) : null;
                return new PayoutRunLine(l.PublicId,
                    new PayoutProvider(provider.PublicId, provider.DisplayName, provider.Type.ToString()),
                    l.GrossPayable, l.CashCommissionDeducted, l.RefundRecoveryDeducted, l.Amount,
                    account is null
                        ? null
                        : new PayoutLineAccount(account.PublicId, "•••• " + account.AccountNumberLast4,
                            account.Status.ToString(), account.HolderNameMismatch),
                    l.Status.ToString(), l.TransferRef, HoldReason(l, account), Concurrency.ETag(l.RowVersion));
            }).ToList())
        {
            Etag = Concurrency.ETag(run.RowVersion),
        };
    }

    public async Task<RunStatusResult> ApproveAsync(Guid runId, string? ifMatch, ApproveRunInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var found = await FindRunAsync(runId, ct).ConfigureAwait(false);
        PayoutRun? done = null;
        await InTransactionAsync(async now =>
        {
            var run = await TrackedRunAsync(found.Id, ifMatch, ct).ConfigureAwait(false);
            RequireRun(run, PayoutRunStatus.Draft, "Only a draft run can be approved.");
            var lines = await db.Set<Payout>().Where(p => p.PayoutRunId == run.Id).ToListAsync(ct).ConfigureAwait(false);
            var changed = input.ConfirmTotal != Total(lines);
            foreach (var line in lines.Where(l => l.Status == PayoutStatus.Pending && !changed))
            {
                var position = await math.PositionAsync(line.ProviderId, run.PeriodEnd, ct).ConfigureAwait(false);
                changed = position.Amount != line.Amount || position.Payable != line.GrossPayable;
            }

            if (changed)
            {
                throw new AppException(ErrorKind.Conflict, TotalChanged,
                    "The amounts changed since this run was prepared. Cancel it and prepare it again.");
            }

            run.Status = PayoutRunStatus.Approved;
            run.ApprovedByUserId = currentUser.RequireUserId();
            run.ApprovedAt = now;
            audit.Add("payout-run.approve", nameof(PayoutRun), run.PublicId.ToString(), currentUser.UserId,
                currentUser.Role ?? "Staff", after: new { Total = input.ConfirmTotal }, note: input.Reason?.Text?.Trim());
            done = run;
        }, ct).ConfigureAwait(false);
        return Counts(done!, await LinesOfAsync(done!.Id, ct).ConfigureAwait(false));
    }

    /// <summary>
    /// Cancels a draft run (D-123): its lines are removed — a draft has no ledger entries yet — and the week can be
    /// prepared again. An approved run can't be cancelled; its lines are marked failed one by one instead.
    /// </summary>
    public async Task<RunStatusResult> CancelAsync(Guid runId, string? ifMatch, LineFailedInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var found = await FindRunAsync(runId, ct).ConfigureAwait(false);
        PayoutRun? done = null;
        await InTransactionAsync(async _ =>
        {
            var run = await TrackedRunAsync(found.Id, ifMatch, ct).ConfigureAwait(false);
            RequireRun(run, PayoutRunStatus.Draft, "Only a draft run can be cancelled.");
            var lines = await db.Set<Payout>().Where(p => p.PayoutRunId == run.Id).ToListAsync(ct).ConfigureAwait(false);
            audit.Add("payout-run.cancel", nameof(PayoutRun), run.PublicId.ToString(), currentUser.UserId,
                currentUser.Role ?? "Staff", before: new { Status = run.Status.ToString(), Lines = lines.Count, Total = Total(lines) },
                after: new { Status = nameof(PayoutRunStatus.Cancelled) }, note: input.Reason?.Text?.Trim());
            db.Set<Payout>().RemoveRange(lines);
            run.Status = PayoutRunStatus.Cancelled;
            done = run;
        }, ct).ConfigureAwait(false);
        return Counts(done!, []);
    }

    /// <summary>The transfer was made: L-8 (cash commission taken from it) and L-9 for each booking it pays.</summary>
    public async Task<LineResult> RecordTransferAsync(Guid runId, Guid lineId, string? ifMatch, RecordTransferInput input,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var run = await FindRunAsync(runId, ct).ConfigureAwait(false);
        var found = await FindLineAsync(run, lineId, ct).ConfigureAwait(false);
        if (input.TransferDate > SlotGrid.NepalDateOf(clock.UtcNow.UtcDateTime))
        {
            throw FieldErrors.Invalid("transferDate", "IN_FUTURE", "The transfer date can't be in the future.");
        }

        AppException? heldBecause = null;
        Payout? done = null;
        await InTransactionAsync(async now =>
        {
            var line = await TrackedLineAsync(found.Id, ifMatch, ct).ConfigureAwait(false);
            var current = await db.Set<PayoutRun>().AsNoTracking().FirstAsync(r => r.Id == run.Id, ct).ConfigureAwait(false);
            if (current.Status != PayoutRunStatus.Approved || line.Status != PayoutStatus.Pending)
            {
                throw StateError(line.Status.ToString(), "Only a pending line of an approved run can be paid.");
            }

            var (accountId, hold) = await math.AccountFor(line.ProviderId, ct).ConfigureAwait(false);
            var position = await math.PositionAsync(line.ProviderId, run.PeriodEnd, ct).ConfigureAwait(false);
            if (hold is not null)
            {
                line.Status = PayoutStatus.Held;
                line.PayoutAccountId = accountId;
                heldBecause = accountId is null
                    ? new AppException(ErrorKind.Conflict, PaymentErrors.PayoutAccountMissing, "This provider has no payout account.")
                    : new AppException(ErrorKind.Conflict, AccountUnderReview,
                        "The payout account changed and is being checked. The line is on hold.");
                done = line;
                return;
            }

            if (position.Payable != line.GrossPayable || position.CashDeduction != line.CashCommissionDeducted
                || position.RecoveryDeduction != line.RefundRecoveryDeducted)
            {
                if (position.Bookings.Any(b => b.Disputed))
                {
                    line.Status = PayoutStatus.Held;
                    heldBecause = PaymentErrors.Dispute();
                    done = line;
                    return;
                }

                throw new AppException(ErrorKind.Conflict, TotalChanged,
                    "The amounts changed since this run was prepared.");
            }

            var reference = input.TransferReference!.Trim();
            var staff = currentUser.RequireUserId();
            CashCommissionSettlement? settlement = null;
            if (line.CashCommissionDeducted > 0)
            {
                settlement = new CashCommissionSettlement
                {
                    ProviderId = line.ProviderId, Amount = line.CashCommissionDeducted,
                    Method = SettlementMethod.DeductedFromPayout, PayoutId = line.Id, Reference = reference,
                    RecordedByUserId = staff, RecordedAt = now,
                };
                db.Set<CashCommissionSettlement>().Add(settlement);
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
                await ledger.PostAsync(new LedgerJournal($"L-8 cash commission taken from payout {reference}")
                    {
                        PayoutId = line.Id, SettlementId = settlement.Id,
                    }
                    .Debit(ProviderPayable, line.CashCommissionDeducted, line.ProviderId)
                    .Credit(ProviderCashCommissionDue, line.CashCommissionDeducted, line.ProviderId), ct)
                    .ConfigureAwait(false);
            }

            foreach (var booking in position.Bookings.Where(b => !b.Disputed))
            {
                await ledger.PostAsync(new LedgerJournal($"L-9 payout {reference}")
                    {
                        BookingId = booking.BookingId, PayoutId = line.Id,
                    }
                    .Debit(ProviderPayable, booking.Net, line.ProviderId).Credit(PaymentClearing, booking.Net), ct)
                    .ConfigureAwait(false);
            }

            // What was taken off (cash commission, refund recovery) stays with the platform instead of being sent.
            var kept = line.CashCommissionDeducted + line.RefundRecoveryDeducted;
            if (kept > 0)
            {
                await ledger.PostAsync(new LedgerJournal($"L-9 deductions kept from payout {reference}") { PayoutId = line.Id }
                    .Debit(PaymentClearing, kept).Credit(ProviderPayable, kept, line.ProviderId), ct).ConfigureAwait(false);
            }

            line.Status = PayoutStatus.Paid;
            line.TransferRef = reference;
            line.PaidAt = now;
            audit.Add("payout.record-transfer", nameof(Payout), line.PublicId.ToString(), currentUser.UserId,
                currentUser.Role ?? "Staff", after: new { line.Amount, Reference = reference, input.TransferDate });
            await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);
            await SettleCommissionsAsync(line.ProviderId, ct).ConfigureAwait(false);
            done = line;
        }, ct).ConfigureAwait(false);

        if (heldBecause is not null)
        {
            throw heldBecause; // the line was saved as held first
        }

        return new LineResult(done!.PublicId, done.Status.ToString(),
            done.PaidAt is { } paid ? DateTime.SpecifyKind(paid, DateTimeKind.Utc) : null, false)
        {
            Etag = Concurrency.ETag(done.RowVersion),
        };
    }

    /// <summary>A transfer bounced: the line fails and carries over; if it had been recorded as paid, it is reversed.</summary>
    public async Task<LineResult> MarkFailedAsync(Guid runId, Guid lineId, string? ifMatch, LineFailedInput input,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var run = await FindRunAsync(runId, ct).ConfigureAwait(false);
        var found = await FindLineAsync(run, lineId, ct).ConfigureAwait(false);
        Payout? done = null;
        await InTransactionAsync(async _ =>
        {
            var line = await TrackedLineAsync(found.Id, ifMatch, ct).ConfigureAwait(false);
            if (line.Status is not (PayoutStatus.Pending or PayoutStatus.Paid))
            {
                throw StateError(line.Status.ToString(), "Only a pending or paid line can be marked failed.");
            }

            if (line.Status == PayoutStatus.Paid)
            {
                var journals = await db.Set<LedgerEntry>().AsNoTracking()
                    .Where(e => e.PayoutId == line.Id && e.ReversesEntryId == null).Select(e => e.JournalId).Distinct()
                    .ToListAsync(ct).ConfigureAwait(false);
                foreach (var journal in journals)
                {
                    await ledger.ReverseAsync(journal, $"L-11 payout {line.TransferRef} failed", ct).ConfigureAwait(false);
                }
            }

            line.Status = PayoutStatus.Failed;
            audit.Add("payout.mark-failed", nameof(Payout), line.PublicId.ToString(), currentUser.UserId,
                currentUser.Role ?? "Staff", after: new { Status = "Failed" }, note: input.Reason?.Text?.Trim());
            await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);
            await SettleCommissionsAsync(line.ProviderId, ct).ConfigureAwait(false);
            done = line;
        }, ct).ConfigureAwait(false);
        return new LineResult(done!.PublicId, done.Status.ToString(), null, true) { Etag = Concurrency.ETag(done.RowVersion) };
    }

    public async Task<RunStatusResult> CloseAsync(Guid runId, string? ifMatch, CancellationToken ct)
    {
        var found = await FindRunAsync(runId, ct).ConfigureAwait(false);
        PayoutRun? done = null;
        await InTransactionAsync(async _ =>
        {
            var run = await TrackedRunAsync(found.Id, ifMatch, ct).ConfigureAwait(false);
            RequireRun(run, PayoutRunStatus.Approved, "Only an approved run can be closed.");
            var lines = await db.Set<Payout>().AsNoTracking().Where(p => p.PayoutRunId == run.Id).ToListAsync(ct)
                .ConfigureAwait(false);
            if (lines.Any(l => l.Status == PayoutStatus.Pending))
            {
                throw new AppException(ErrorKind.Conflict, LinesPending, "Record or fail every pending line first.");
            }

            run.Status = lines.Any(l => l.Status == PayoutStatus.Failed) ? PayoutRunStatus.PartlyFailed : PayoutRunStatus.Paid;
            audit.Add("payout-run.mark-paid", nameof(PayoutRun), run.PublicId.ToString(), currentUser.UserId,
                currentUser.Role ?? "Staff", after: new { Status = run.Status.ToString() });
            done = run;
        }, ct).ConfigureAwait(false);
        return Counts(done!, await LinesOfAsync(done!.Id, ct).ConfigureAwait(false));
    }

    /// <summary>
    /// Cash commission rows are Settled oldest first, as far as the settlements in the ledger (L-8, L-10, less any
    /// reversal) cover them.
    /// </summary>
    internal async Task SettleCommissionsAsync(long providerId, CancellationToken ct)
    {
        var due = await accounts.IdOfAsync(ProviderCashCommissionDue, providerId, ct).ConfigureAwait(false);
        var settled = await db.Set<LedgerEntry>().AsNoTracking().Where(e => e.AccountId == due && e.SettlementId != null)
            .SumAsync(e => e.Credit - e.Debit, ct).ConfigureAwait(false);
        var rows = await (from commission in db.Set<Commission>()
                          join booking in db.Set<Booking>() on commission.BookingId equals booking.Id // tracked: rows change
                          where booking.ProviderId == providerId
                                && commission.CollectionMethod == CommissionCollection.OwedFromCash
                                && commission.Status != CommissionStatus.Reversed && commission.CommissionAmount > 0
                                && db.Set<Payment>().Any(p => p.BookingId == booking.Id && p.Status == PaymentStatus.Paid
                                                              && p.Method == PaymentMethod.Cash)
                          orderby booking.CompletedAt, booking.Id
                          select commission).ToListAsync(ct).ConfigureAwait(false);
        var covered = 0m;
        foreach (var row in rows)
        {
            covered += row.CommissionAmount;
            row.Status = covered <= settled ? CommissionStatus.Settled : CommissionStatus.Pending;
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    internal static string? HoldReason(Payout line, PayoutAccount? account) =>
        line.Status != PayoutStatus.Held ? null
        : account is null ? "NoPayoutAccount"
        : account.Status == PayoutAccountStatus.PendingReview ? "AccountUnderReview"
        : "OpenDispute";

    private static decimal Total(IEnumerable<Payout> lines) =>
        lines.Where(l => l.Status != PayoutStatus.Held).Sum(l => l.Amount);

    private Task<List<Payout>> LinesOfAsync(int runId, CancellationToken ct) =>
        db.Set<Payout>().AsNoTracking().Where(p => p.PayoutRunId == runId).ToListAsync(ct);

    private static RunStatusResult Counts(PayoutRun run, List<Payout> lines) =>
        new(run.Status.ToString(), lines.Count(l => l.Status == PayoutStatus.Paid),
            lines.Count(l => l.Status == PayoutStatus.Failed), lines.Count(l => l.Status == PayoutStatus.Held))
        {
            Etag = Concurrency.ETag(run.RowVersion),
        };

    private async Task<PayoutRun> FindRunAsync(Guid runId, CancellationToken ct) =>
        await db.Set<PayoutRun>().AsNoTracking().FirstOrDefaultAsync(r => r.PublicId == runId, ct).ConfigureAwait(false)
        ?? throw AppException.NotFound();

    private async Task<Payout> FindLineAsync(PayoutRun run, Guid lineId, CancellationToken ct) =>
        await db.Set<Payout>().AsNoTracking().FirstOrDefaultAsync(p => p.PublicId == lineId && p.PayoutRunId == run.Id, ct)
            .ConfigureAwait(false)
        ?? throw AppException.NotFound();

    private async Task<PayoutRun> TrackedRunAsync(int id, string? ifMatch, CancellationToken ct)
    {
        var run = await db.Set<PayoutRun>().FirstAsync(r => r.Id == id, ct).ConfigureAwait(false);
        await db.Entry(run).ReloadAsync(ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(run.RowVersion));
        return run;
    }

    private async Task<Payout> TrackedLineAsync(long id, string? ifMatch, CancellationToken ct)
    {
        var line = await db.Set<Payout>().FirstAsync(p => p.Id == id, ct).ConfigureAwait(false);
        await db.Entry(line).ReloadAsync(ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(line.RowVersion));
        return line;
    }

    private static void RequireRun(PayoutRun run, PayoutRunStatus status, string message)
    {
        if (run.Status != status)
        {
            throw StateError(run.Status.ToString(), message);
        }
    }

    private static AppException StateError(string current, string message) =>
        new AppException(ErrorKind.Conflict, BookingErrors.InvalidStateTransition, message)
            .WithDetail("currentStatus", current);

    /// <summary>
    /// One transaction. Two staff paying one line at once can't both succeed: the line's row version makes the second
    /// save fail (412) and its journals roll back with it.
    /// </summary>
    private async Task InTransactionAsync(Func<DateTime, Task> change, CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            await change(clock.UtcNow.UtcDateTime).ConfigureAwait(false);
            await db.SaveChangesOrFailIfChangedAsync(token).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }
}
