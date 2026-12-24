using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Payments.Contracts;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;
using static WorkerMarketplace.Core.Payments.LedgerAccountType;

namespace WorkerMarketplace.Application.Payments;

/// <summary>
/// Staff money around payouts (step 9.6, D-110): provider balances, cash commission settlements received outside a
/// payout (L-10), and reviewing payout accounts before the first payout to them (FR-PAY-020).
/// </summary>
public sealed class PayoutReviewService(
    IAppDbContext db,
    PayoutMath math,
    PayoutService payouts,
    Ledger ledger,
    AuditTrail audit,
    ICurrentUser currentUser,
    IClock clock)
{
    public const string AmountExceedsOwed = "AMOUNT_EXCEEDS_OWED";

    /// <summary>Provider balances by name; with payableOnly, only those whose next payout would pay them something
    /// (net above zero) — the same providers the dashboard's "payouts due" card counts.</summary>
    public async Task<ProviderBalanceList> BalancesAsync(int page, int pageSize, CancellationToken ct, bool payableOnly = false)
    {
        var providerIds = await math.ProvidersWithMoneyAsync(ct).ConfigureAwait(false);
        var providers = await db.Set<Provider>().AsNoTracking().Where(p => providerIds.Contains(p.Id))
            .OrderBy(p => p.DisplayName).ThenBy(p => p.Id).ToListAsync(ct).ConfigureAwait(false);
        var positions = new Dictionary<long, PayoutMath.Position>();
        foreach (var provider in providers)
        {
            positions[provider.Id] = await math.PositionAsync(provider.Id, null, ct).ConfigureAwait(false);
        }

        if (payableOnly)
        {
            providers = providers.Where(p => Net(positions[p.Id]) > 0).ToList();
        }

        var items = new List<ProviderBalance>();
        foreach (var provider in providers.Skip((page - 1) * pageSize).Take(pageSize))
        {
            var position = positions[provider.Id];
            var (_, hold) = await math.AccountFor(provider.Id, ct).ConfigureAwait(false);
            var lastPaid = await db.Set<Payout>().AsNoTracking()
                .Where(p => p.ProviderId == provider.Id && p.Status == PayoutStatus.Paid)
                .MaxAsync(p => p.PaidAt, ct).ConfigureAwait(false);
            var underReview = hold is not null ? position.Payable : 0;
            items.Add(new ProviderBalance(provider.PublicId, provider.DisplayName, position.Payable,
                position.CashCommissionOwed, Math.Max(0, position.RecoveryPending), position.HeldForDispute, underReview,
                hold switch { null => "Active", "AccountUnderReview" => "PendingReview", _ => "Missing" },
                Net(position),
                lastPaid is { } at ? DateTime.SpecifyKind(at, DateTimeKind.Utc) : null));
        }

        return new ProviderBalanceList(items, page, pageSize, providers.Count);
    }

    /// <summary>What the next payout would pay: payable less cash commission owed and refunds still to recover.</summary>
    internal static decimal Net(PayoutMath.Position position) =>
        position.Payable - position.CashCommissionOwed - Math.Max(0, position.RecoveryPending);

    public async Task<SettlementOverview> SettlementsAsync(CancellationToken ct)
    {
        var owed = new List<OwedCommission>();
        foreach (var providerId in await math.ProvidersWithMoneyAsync(ct).ConfigureAwait(false))
        {
            var balance = await ledger.BalanceAsync(ProviderCashCommissionDue, providerId, ct).ConfigureAwait(false);
            if (balance > 0)
            {
                var provider = await db.Set<Provider>().AsNoTracking().FirstAsync(p => p.Id == providerId, ct)
                    .ConfigureAwait(false);
                owed.Add(new OwedCommission(provider.PublicId, provider.DisplayName, balance));
            }
        }

        var rows = await (from settlement in db.Set<CashCommissionSettlement>().AsNoTracking()
                          join provider in db.Set<Provider>().AsNoTracking() on settlement.ProviderId equals provider.Id
                          orderby settlement.RecordedAt descending, settlement.Id descending
                          select new SettlementRow(settlement.PublicId, provider.DisplayName, settlement.Amount,
                              settlement.Method.ToString(), settlement.Reference,
                              DateTime.SpecifyKind(settlement.RecordedAt, DateTimeKind.Utc)))
            .Take(100).ToListAsync(ct).ConfigureAwait(false);
        return new SettlementOverview(owed.OrderByDescending(o => o.CashCommissionOwed).ToList(), rows);
    }

    /// <summary>Cash commission paid to the platform outside a payout (L-10, into PlatformBank).</summary>
    public async Task<SettlementRecorded> RecordSettlementAsync(SettlementInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var provider = await db.Set<Provider>().AsNoTracking().FirstOrDefaultAsync(p => p.PublicId == input.ProviderId, ct)
                           .ConfigureAwait(false)
                       ?? throw FieldErrors.Invalid("providerId", "NOT_FOUND", "No such provider.");
        if (input.ReceivedOn > SlotGrid.NepalDateOf(clock.UtcNow.UtcDateTime))
        {
            throw FieldErrors.Invalid("receivedOn", "IN_FUTURE", "The date can't be in the future.");
        }

        CashCommissionSettlement? settlement = null;
        decimal remaining = 0;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            var owed = await ledger.BalanceAsync(ProviderCashCommissionDue, provider.Id, token).ConfigureAwait(false);
            if (input.Amount > owed)
            {
                throw new AppException(ErrorKind.BusinessRule, AmountExceedsOwed,
                    $"This provider owes {owed:0.##}; the amount can't be more.");
            }

            settlement = new CashCommissionSettlement
            {
                ProviderId = provider.Id, Amount = input.Amount!.Value,
                Method = Enum.Parse<SettlementMethod>(input.Method!), Reference = input.Reference!.Trim(),
                RecordedByUserId = currentUser.RequireUserId(), RecordedAt = clock.UtcNow.UtcDateTime,
            };
            db.Set<CashCommissionSettlement>().Add(settlement);
            await db.SaveChangesAsync(token).ConfigureAwait(false);
            await ledger.PostAsync(new LedgerJournal($"L-10 cash commission received {settlement.Reference}")
                {
                    SettlementId = settlement.Id,
                }
                .Debit(PlatformBank, settlement.Amount)
                .Credit(ProviderCashCommissionDue, settlement.Amount, provider.Id), token).ConfigureAwait(false);
            audit.Add("settlement.record", nameof(CashCommissionSettlement), settlement.PublicId.ToString(),
                currentUser.UserId, currentUser.Role ?? "Staff",
                after: new { settlement.Amount, input.Method, settlement.Reference, input.ReceivedOn });
            await db.SaveChangesAsync(token).ConfigureAwait(false);
            await payouts.SettleCommissionsAsync(provider.Id, token).ConfigureAwait(false);
            remaining = owed - settlement.Amount;
            await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
        return new SettlementRecorded(settlement!.PublicId, remaining);
    }

    public async Task<PayoutAccountReviewList> AccountsAsync(PayoutAccountStatus status, int page, int pageSize,
        CancellationToken ct)
    {
        var query = db.Set<PayoutAccount>().AsNoTracking().Where(a => a.Status == status);
        var total = await query.CountAsync(ct).ConfigureAwait(false);
        var rows = await query.OrderBy(a => a.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct)
            .ConfigureAwait(false);
        var items = new List<PayoutAccountReviewItem>();
        foreach (var account in rows)
        {
            var provider = await db.Set<Provider>().AsNoTracking().FirstAsync(p => p.Id == account.ProviderId, ct)
                .ConfigureAwait(false);
            var legalName = provider.Type == ProviderType.Company
                ? await db.Set<CompanyProfile>().AsNoTracking().Where(c => c.ProviderId == provider.Id)
                    .Select(c => c.LegalName).FirstOrDefaultAsync(ct).ConfigureAwait(false)
                : await db.Set<WorkerProfile>().AsNoTracking().Where(w => w.UserId == provider.OwnerUserId)
                    .Select(w => w.LegalFullName).FirstOrDefaultAsync(ct).ConfigureAwait(false);
            var held = status == PayoutAccountStatus.PendingReview
                ? (await math.PositionAsync(provider.Id, null, ct).ConfigureAwait(false)).Payable
                : 0;
            items.Add(new PayoutAccountReviewItem(account.PublicId,
                new PayoutProvider(provider.PublicId, provider.DisplayName, provider.Type.ToString()), legalName,
                account.Method.ToString(), account.AccountHolderName, account.BankOrWalletName, account.BranchName,
                "•••• " + account.AccountNumberLast4, account.HolderNameMismatch, account.Status.ToString(),
                DateTime.SpecifyKind(account.CreatedAt, DateTimeKind.Utc), held, Concurrency.ETag(account.RowVersion)));
        }

        return new PayoutAccountReviewList(items, page, pageSize, total);
    }

    /// <summary>
    /// The account is in use from now on: the previous one is Replaced, and lines of draft runs held for this review are
    /// released to it.
    /// </summary>
    public Task<AccountDecision> AcceptAsync(Guid accountId, string? ifMatch, ReasonBlock reason, CancellationToken ct) =>
        DecideAsync(accountId, ifMatch, reason, accept: true, ct);

    /// <summary>
    /// The account is refused (the reason is shown to the provider); an earlier Active account stays in use, otherwise
    /// payouts stay held until a new account is accepted.
    /// </summary>
    public Task<AccountDecision> RejectAsync(Guid accountId, string? ifMatch, ReasonBlock reason, CancellationToken ct) =>
        DecideAsync(accountId, ifMatch, reason, accept: false, ct);

    private async Task<AccountDecision> DecideAsync(Guid accountId, string? ifMatch, ReasonBlock reason, bool accept,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(reason);
        var found = await db.Set<PayoutAccount>().AsNoTracking().FirstOrDefaultAsync(a => a.PublicId == accountId, ct)
                        .ConfigureAwait(false)
                    ?? throw AppException.NotFound();
        AccountDecision? result = null;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            var account = await db.Set<PayoutAccount>().FirstAsync(a => a.Id == found.Id, token).ConfigureAwait(false);
            await db.Entry(account).ReloadAsync(token).ConfigureAwait(false);
            Concurrency.Require(ifMatch, Concurrency.ETag(account.RowVersion));
            if (account.Status != PayoutAccountStatus.PendingReview)
            {
                throw new AppException(ErrorKind.Conflict, BookingErrors.InvalidStateTransition,
                    "Only an account waiting for review can be accepted or rejected.")
                    .WithDetail("currentStatus", account.Status.ToString());
            }

            var active = await db.Set<PayoutAccount>()
                .FirstOrDefaultAsync(a => a.ProviderId == account.ProviderId && a.Status == PayoutAccountStatus.Active, token)
                .ConfigureAwait(false);
            if (accept && active is not null)
            {
                active.Status = PayoutAccountStatus.Replaced;
                await db.SaveChangesOrFailIfChangedAsync(token).ConfigureAwait(false); // one Active at a time
            }

            account.Status = accept ? PayoutAccountStatus.Active : PayoutAccountStatus.Rejected;
            var paysTo = accept ? account.Id : active?.Id;

            // Lines of runs not yet approved that waited for this review.
            var held = await (from line in db.Set<Payout>()
                              join run in db.Set<PayoutRun>() on line.PayoutRunId equals run.Id // tracked: lines change
                              where line.ProviderId == account.ProviderId && line.Status == PayoutStatus.Held
                                    && line.PayoutAccountId == account.Id && run.Status == PayoutRunStatus.Draft
                              select line).ToListAsync(token).ConfigureAwait(false);
            var released = 0;
            foreach (var line in held)
            {
                line.PayoutAccountId = paysTo;
                if (paysTo is not null)
                {
                    line.Status = PayoutStatus.Pending;
                    released++;
                }
            }

            audit.Add(accept ? "payout-account.accept" : "payout-account.reject", nameof(PayoutAccount),
                account.PublicId.ToString(), currentUser.UserId, currentUser.Role ?? "Staff",
                after: new { Status = account.Status.ToString(), Last4 = account.AccountNumberLast4 },
                note: reason.Text?.Trim());
            await db.SaveChangesOrFailIfChangedAsync(token).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
            result = new AccountDecision(account.PublicId, account.Status.ToString(), released,
                !accept && active is not null);
        }, ct).ConfigureAwait(false);
        return result!;
    }
}
