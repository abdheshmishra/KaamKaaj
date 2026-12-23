using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Payments;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Core.Payments.LedgerAccountType;

namespace WorkerMarketplace.Tests.Payments;

/// <summary>
/// The platform's books (step 9.1, D-104): every posting of API_PAYMENTS_ADMIN_SUPPORT §2 balances, the worked example
/// gives its numbers, unbalanced or malformed journals are refused, corrections are reversals, ledger lines can't be
/// changed, and the nightly check finds a journal written around the posting service.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class LedgerTests : IDisposable
{
    private readonly AuthApiFactory _factory;

    public LedgerTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
    }

    public void Dispose() => _factory.Dispose();

    [DatabaseFact]
    public async Task Every_posting_in_the_design_balances_and_leaves_the_expected_balances()
    {
        var provider = await ProviderAsync();
        const decimal F = 2500, C = 250, V = 300, P = 2500, R = 800, Cr = 80, X = 1000, K = 100, S = 50;
        var before = await PlatformBalancesAsync();

        await PostAndSaveAsync(
            // L-1 job price due; L-2 paid online.
            new LedgerJournal("L-1").Debit(CustomerReceivable, F).Credit(ProviderPayable, F - C, provider).Credit(PlatformCommission, C),
            new LedgerJournal("L-2").Debit(PaymentClearing, P).Credit(CustomerReceivable, P),
            // L-1v visit fee due, L-3 paid in cash with no commission (Cp = 0).
            new LedgerJournal("L-1v").Debit(CustomerReceivable, V).Credit(ProviderPayable, V, provider),
            new LedgerJournal("L-3").Debit(CashHeldByProvider, V, provider).Debit(ProviderPayable, V, provider)
                .Credit(CustomerReceivable, V).Credit(CashHeldByProvider, V, provider),
            // L-6a provider-fault refund, L-6b processed online.
            new LedgerJournal("L-6a").Debit(ProviderPayable, R - Cr, provider).Debit(PlatformCommission, Cr).Credit(RefundsPayable, R),
            new LedgerJournal("L-6b").Debit(RefundsPayable, R).Credit(PaymentClearing, R),
            // L-8 cash commission deducted from a payout, L-9 payout paid, L-10 settlement received.
            new LedgerJournal("L-8").Debit(ProviderPayable, K, provider).Credit(ProviderCashCommissionDue, K, provider),
            new LedgerJournal("L-9").Debit(ProviderPayable, X, provider).Credit(PaymentClearing, X),
            new LedgerJournal("L-10").Debit(PlatformBank, S).Credit(ProviderCashCommissionDue, S, provider));

        // Changes in balance (debits − credits): the books add up to what happened.
        var after = await PlatformBalancesAsync();
        Assert.Equal(0, after[CustomerReceivable] - before[CustomerReceivable]); // 2500 + 300 owed, all paid
        Assert.Equal(P - R - X, after[PaymentClearing] - before[PaymentClearing]); // 2500 in, 800 refunded, 1000 paid out
        Assert.Equal(-(C - Cr), after[PlatformCommission] - before[PlatformCommission]); // earned 250, gave back 80
        Assert.Equal(0, after[RefundsPayable] - before[RefundsPayable]);
        Assert.Equal(S, after[PlatformBank] - before[PlatformBank]);
        Assert.Equal(0, await BalanceAsync(CashHeldByProvider, provider));
        // Owed to the provider: 2250 + 300 (fee) − 300 (cash kept) − 720 (refund) − 100 (commission) − 1000 (paid).
        Assert.Equal(-(F - C + V - V - (R - Cr) - K - X), await BalanceAsync(ProviderPayable, provider));
        // Commission settled (taken from the payout, then paid in) with nothing posted as due here.
        Assert.Equal(-(K + S), await BalanceAsync(ProviderCashCommissionDue, provider));
        Assert.Empty(await UnbalancedAsync());
    }

    [DatabaseFact]
    public async Task The_worked_example_gives_the_designed_numbers()
    {
        var provider = await ProviderAsync();
        var before = await PlatformBalancesAsync();

        // Provider-fault refund R = 800 on F = 2500 at 10 %: Cr = 80.
        await PostAndSaveAsync(new LedgerJournal("L-6a").Debit(ProviderPayable, 720, provider)
            .Debit(PlatformCommission, 80).Credit(RefundsPayable, 800));
        Assert.Equal(720, await BalanceAsync(ProviderPayable, provider));
        Assert.Equal(-800, (await PlatformBalancesAsync())[RefundsPayable] - before[RefundsPayable]);

        // Platform-fault price reduction D = 800: customer pays 1700, provider still gets 2250, platform keeps 170.
        await PostAndSaveAsync(new LedgerJournal("L-1q").Debit(CustomerReceivable, 1700).Debit(PlatformRefundExpense, 720)
            .Credit(ProviderPayable, 2250, provider).Credit(PlatformCommission, 170));
        Assert.Equal(720 - 2250, await BalanceAsync(ProviderPayable, provider));
        var after = await PlatformBalancesAsync();
        Assert.Equal(80 - 170, after[PlatformCommission] - before[PlatformCommission]);
        Assert.Equal(1700, after[CustomerReceivable] - before[CustomerReceivable]);
        Assert.Equal(720, after[PlatformRefundExpense] - before[PlatformRefundExpense]);
        Assert.Empty(await UnbalancedAsync());
    }

    [DatabaseFact]
    public async Task Unbalanced_or_malformed_journals_are_refused_and_nothing_is_written()
    {
        var provider = await ProviderAsync();
        using var scope = _factory.Services.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<Ledger>();

        var unbalanced = await Assert.ThrowsAsync<InvalidOperationException>(() => ledger.PostAsync(
            new LedgerJournal("bad").Debit(CustomerReceivable, 2500).Credit(ProviderPayable, 2250, provider), default));
        Assert.Contains("not balanced", unbalanced.Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => ledger.PostAsync(
            new LedgerJournal("one line").Debit(CustomerReceivable, 10), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ledger.PostAsync(
            new LedgerJournal("no provider").Debit(CustomerReceivable, 10).Credit(ProviderPayable, 10), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ledger.PostAsync(
            new LedgerJournal("platform with provider").Debit(CustomerReceivable, 10, provider).Credit(ProviderPayable, 10, provider), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ledger.PostAsync(
            new LedgerJournal("fractions").Debit(CustomerReceivable, 10.005m).Credit(PlatformCommission, 10.005m), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ledger.PostAsync(
            new LedgerJournal("negative").Debit(CustomerReceivable, -10).Credit(PlatformCommission, -10), default));

        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        Assert.Empty(db.Set<LedgerEntry>().Local);
    }

    [DatabaseFact]
    public async Task A_correction_is_a_reversal_then_the_right_posting_and_a_journal_is_reversed_once()
    {
        var provider = await ProviderAsync();
        var before = await PlatformBalancesAsync();
        var wrong = await PostAndSaveAsync(new LedgerJournal("L-1 on 2500").Debit(CustomerReceivable, 2500)
            .Credit(ProviderPayable, 2250, provider).Credit(PlatformCommission, 250));

        // The admin accepted 2000 instead (FR-PAY-019): reverse, then post on 2000 with commission on 2000.
        using (var scope = _factory.Services.CreateScope())
        {
            var ledger = scope.ServiceProvider.GetRequiredService<Ledger>();
            await ledger.ReverseAsync(wrong[0], "L-11 re-basing", default);
            await ledger.PostAsync(new LedgerJournal("L-1 on 2000").Debit(CustomerReceivable, 2000)
                .Credit(ProviderPayable, 1800, provider).Credit(PlatformCommission, 200), default);
            await scope.ServiceProvider.GetRequiredService<IAppDbContext>().SaveChangesAsync();
        }

        var after = await PlatformBalancesAsync();
        Assert.Equal(2000, after[CustomerReceivable] - before[CustomerReceivable]);
        Assert.Equal(-1800, await BalanceAsync(ProviderPayable, provider));
        Assert.Equal(-200, after[PlatformCommission] - before[PlatformCommission]);
        var reversal = await _factory.WithDbValueAsync(db => db.Set<LedgerEntry>()
            .Where(e => e.Description == "L-11 re-basing").ToListAsync());
        Assert.Equal(3, reversal.Count);
        Assert.All(reversal, line => Assert.NotNull(line.ReversesEntryId));

        using (var scope = _factory.Services.CreateScope())
        {
            var again = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                scope.ServiceProvider.GetRequiredService<Ledger>().ReverseAsync(wrong[0], "twice", default));
            Assert.Contains("already been reversed", again.Message);
        }

        Assert.Empty(await UnbalancedAsync());
    }

    [DatabaseFact]
    public async Task Ledger_lines_cannot_be_changed()
    {
        var journal = await PostAndSaveAsync(new LedgerJournal("L-2").Debit(PaymentClearing, 100).Credit(CustomerReceivable, 100));
        var id = journal[0];

        var change = await Assert.ThrowsAsync<SqlException>(() => _factory.WithDbAsync(db =>
            db.Set<LedgerEntry>().Where(e => e.JournalId == id).ExecuteUpdateAsync(s => s.SetProperty(e => e.Description, "edited"))));
        Assert.Contains("append-only", change.Message);
    }

    [DatabaseFact]
    public async Task Ledger_lines_cannot_be_deleted()
    {
        var journal = await PostAndSaveAsync(new LedgerJournal("L-2").Debit(PaymentClearing, 100).Credit(CustomerReceivable, 100));
        var id = journal[0];

        var delete = await Assert.ThrowsAsync<SqlException>(() => _factory.WithDbAsync(db =>
            db.Set<LedgerEntry>().Where(e => e.JournalId == id).ExecuteDeleteAsync()));
        Assert.Contains("cannot be deleted", delete.Message);
    }

    [DatabaseFact]
    public async Task The_nightly_check_finds_a_journal_written_around_the_posting_service()
    {
        var accountId = await _factory.WithDbValueAsync(db =>
            db.Set<LedgerAccount>().Where(a => a.AccountType == PaymentClearing).Select(a => a.Id).SingleAsync());
        var bad = Guid.CreateVersion7();
        await _factory.WithDbAsync(async db =>
        {
            db.Set<LedgerEntry>().Add(new LedgerEntry
            {
                JournalId = bad, AccountId = accountId, Debit = 99, Description = "manual fix gone wrong",
                PostedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        });

        var found = await UnbalancedAsync();

        Assert.Contains(bad, found);
        Assert.Contains(_factory.Logs.Lines, line => line.Contains(bad.ToString(), StringComparison.Ordinal) && line.Contains("is not balanced", StringComparison.Ordinal));
    }

    [DatabaseFact]
    public async Task A_providers_accounts_are_made_once_and_kept_apart_from_other_providers()
    {
        var first = await ProviderAsync();
        var second = await ProviderAsync();
        using var scope = _factory.Services.CreateScope();
        var accounts = scope.ServiceProvider.GetRequiredService<ILedgerAccounts>();

        var a = await accounts.IdOfAsync(ProviderPayable, first, default);
        var again = await accounts.IdOfAsync(ProviderPayable, first, default);
        var other = await accounts.IdOfAsync(ProviderPayable, second, default);
        using var fresh = _factory.Services.CreateScope();
        var fromNewRequest = await fresh.ServiceProvider.GetRequiredService<ILedgerAccounts>()
            .IdOfAsync(ProviderPayable, first, default);

        Assert.Equal(a, again);
        Assert.Equal(a, fromNewRequest);
        Assert.NotEqual(a, other);
        await Assert.ThrowsAsync<ArgumentException>(() => accounts.IdOfAsync(PlatformBank, first, default));
    }

    private BookingTestWorld? _world;

    /// <summary>A new worker; the test world (places, a service) is set up once per test.</summary>
    private async Task<long> ProviderAsync()
    {
        _world ??= await BookingTestWorld.CreateAsync(_factory);
        return (await _world.WorkerAsync()).Provider.Id;
    }

    /// <summary>Posts the journals in one save, as a business change would; returns their ids.</summary>
    private async Task<List<Guid>> PostAndSaveAsync(params LedgerJournal[] journals)
    {
        using var scope = _factory.Services.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<Ledger>();
        var ids = new List<Guid>();
        foreach (var journal in journals)
        {
            ids.Add(await ledger.PostAsync(journal, default));
        }

        await scope.ServiceProvider.GetRequiredService<IAppDbContext>().SaveChangesAsync();
        return ids;
    }

    private async Task<decimal> BalanceAsync(LedgerAccountType type, long? providerId = null)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<Ledger>().BalanceAsync(type, providerId, default);
    }

    /// <summary>Platform accounts are shared by the whole dev database, so tests compare before and after.</summary>
    private async Task<Dictionary<LedgerAccountType, decimal>> PlatformBalancesAsync()
    {
        var balances = new Dictionary<LedgerAccountType, decimal>();
        foreach (var type in Enum.GetValues<LedgerAccountType>().Where(t => !LedgerAccount.IsProviderAccount(t)))
        {
            balances[type] = await BalanceAsync(type);
        }

        return balances;
    }

    private async Task<IReadOnlyList<Guid>> UnbalancedAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<LedgerCheck>().FindUnbalancedJournalsAsync(default);
    }
}
