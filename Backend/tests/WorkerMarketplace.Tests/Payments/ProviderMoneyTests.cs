using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Payments;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Infrastructure.Payments;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Payments;

/// <summary>
/// What providers and company admins see about their money (step 9.4, D-108): earnings per booking, the summary with
/// cash commission owed and the next payout, payouts and their bookings, the payout account (encrypted, masked,
/// reviewed) and company earnings and reports. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class ProviderMoneyTests : IDisposable
{
    private const string Earnings = "/api/v1/provider/earnings";
    private const string Summary = "/api/v1/provider/earnings/summary";
    private const string Payouts = "/api/v1/provider/payouts";
    private const string PayoutAccountUrl = "/api/v1/provider/payout-account";
    private const string ReturnUrl = "http://localhost:5173/bookings/pay-return";
    private const string FullNumber = "01234567894821";

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;
    private BookingTestWorld? _world;

    public ProviderMoneyTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [DatabaseFact]
    public async Task Earnings_show_each_booking_and_the_summary_follows_the_ledger_and_the_account()
    {
        _world = await BookingTestWorld.CreateAsync(_factory);
        await _world.SetCommissionAsync(10);
        var customer = await _world.CustomerAsync();
        var worker = await _world.WorkerAsync();
        var online = await CompletedJobAsync(customer, worker, "Online", "10:00");
        await PayOnlineAsync(customer, online);
        var cash = await SubmittedJobAsync(customer, worker, "Cash", "14:00");
        await _client.Post(worker.Account, Booking(cash) + "/cash/record", new { purpose = "BookingPayment", amount = 600 });
        await _client.Post(customer.Account, Booking(cash) + "/confirm-completion", new { cashAmountConfirmed = 600 });

        var today = Today();
        var range = $"?from={today.AddDays(-7):yyyy-MM-dd}&to={today.AddDays(7):yyyy-MM-dd}";
        var earnings = await Json(await _client.Get(worker.Account, Earnings + range));
        var summary = await Json(await _client.Get(worker.Account, Summary + range));
        var paged = await Json(await _client.Get(worker.Account, Earnings + range + "&pageSize=1&page=2"));

        var rows = earnings.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, earnings.GetProperty("totalCount").GetInt32());
        Assert.All(rows, r => Assert.Equal(
            r.GetProperty("gross").GetDecimal() - r.GetProperty("commission").GetDecimal(), r.GetProperty("net").GetDecimal()));
        var onlineRow = rows.Single(r => r.GetProperty("bookingPublicId").GetString() == online);
        var cashRow = rows.Single(r => r.GetProperty("bookingPublicId").GetString() == cash);
        Assert.Equal((600m, 60m, 540m), (onlineRow.GetProperty("gross").GetDecimal(),
            onlineRow.GetProperty("commission").GetDecimal(), onlineRow.GetProperty("net").GetDecimal()));
        Assert.Equal("Paid", onlineRow.GetProperty("paymentStatus").GetString());
        Assert.Equal("OnHoldAccountReview", onlineRow.GetProperty("payoutStatus").GetString()); // no account yet
        Assert.Equal("Cash", cashRow.GetProperty("method").GetString());
        Assert.Equal("CommissionOwed", cashRow.GetProperty("payoutStatus").GetString());
        Assert.Single(paged.GetProperty("items").EnumerateArray());

        Assert.Equal((1200m, 120m, 1080m), (summary.GetProperty("gross").GetDecimal(),
            summary.GetProperty("commission").GetDecimal(), summary.GetProperty("net").GetDecimal()));
        Assert.Equal(60m, summary.GetProperty("cashCommissionOwed").GetDecimal());
        Assert.Equal(60m, await OwedInLedgerAsync(worker.Provider.Id));
        var job = Assert.Single(summary.GetProperty("cashCommissionJobs").EnumerateArray());
        Assert.Equal(60m, job.GetProperty("commission").GetDecimal());
        var next = summary.GetProperty("nextPayout");
        Assert.Equal(DayOfWeek.Friday, DateOnly.Parse(next.GetProperty("expectedDate").GetString()!, System.Globalization.CultureInfo.InvariantCulture).DayOfWeek);
        Assert.Equal(0m, next.GetProperty("estimatedAmount").GetDecimal());
        Assert.Equal(540m, next.GetProperty("heldAmount").GetDecimal());
        Assert.Equal("Missing", next.GetProperty("payoutAccountStatus").GetString());

        // An account is added (held while under review), then accepted: the online net minus cash commission is due.
        await SaveAccountAsync(worker.Account, null);
        var reviewing = await Json(await _client.Get(worker.Account, Summary + range));
        await AcceptAccountsAsync(worker.Provider.Id);
        var accepted = await Json(await _client.Get(worker.Account, Summary + range));
        var acceptedRows = await Json(await _client.Get(worker.Account, Earnings + range));

        Assert.Equal("PendingReview", reviewing.GetProperty("nextPayout").GetProperty("payoutAccountStatus").GetString());
        Assert.Equal(540m, reviewing.GetProperty("nextPayout").GetProperty("heldAmount").GetDecimal());
        Assert.Equal("Active", accepted.GetProperty("nextPayout").GetProperty("payoutAccountStatus").GetString());
        Assert.Equal(480m, accepted.GetProperty("nextPayout").GetProperty("estimatedAmount").GetDecimal());
        Assert.Equal(0m, accepted.GetProperty("nextPayout").GetProperty("heldAmount").GetDecimal());
        Assert.Equal("Pending", acceptedRows.GetProperty("items").EnumerateArray()
            .Single(r => r.GetProperty("bookingPublicId").GetString() == online).GetProperty("payoutStatus").GetString());
    }

    /// <summary>
    /// A job finished late in the Nepal evening belongs to that Nepal day, whatever time zone the server itself runs in
    /// (found in step 9.8: day edges without a UTC mark were shifted by the machine's own offset).
    /// </summary>
    [DatabaseFact]
    public async Task A_job_finished_late_in_the_evening_counts_for_that_day()
    {
        _world = await BookingTestWorld.CreateAsync(_factory);
        await _world.SetCommissionAsync(10);
        var customer = await _world.CustomerAsync();
        var worker = await _world.WorkerAsync();
        var online = await CompletedJobAsync(customer, worker, "Online", "10:00");
        var day = Today();
        var lateEvening = DateTime.SpecifyKind(day.ToDateTime(new TimeOnly(23, 30)), DateTimeKind.Utc).AddHours(-5).AddMinutes(-45);
        var nextMorning = lateEvening.AddHours(1); // 00:30 the next Nepal day
        await _factory.WithDbAsync(async db =>
        {
            var booking = await db.Set<Booking>().SingleAsync(b => b.PublicId == Guid.Parse(online));
            booking.CompletedAt = lateEvening;
            await db.SaveChangesAsync();
        });

        var sameDay = await Json(await _client.Get(worker.Account, $"{Earnings}?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}"));
        var nextDay = await Json(await _client.Get(worker.Account, $"{Earnings}?from={day.AddDays(1):yyyy-MM-dd}&to={day.AddDays(1):yyyy-MM-dd}"));
        Assert.Equal(1, sameDay.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, nextDay.GetProperty("totalCount").GetInt32());

        await _factory.WithDbAsync(async db =>
        {
            var booking = await db.Set<Booking>().SingleAsync(b => b.PublicId == Guid.Parse(online));
            booking.CompletedAt = nextMorning;
            await db.SaveChangesAsync();
        });
        var movedSameDay = await Json(await _client.Get(worker.Account, $"{Earnings}?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}"));
        var movedNextDay = await Json(await _client.Get(worker.Account, $"{Earnings}?from={day.AddDays(1):yyyy-MM-dd}&to={day.AddDays(1):yyyy-MM-dd}"));
        Assert.Equal(0, movedSameDay.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, movedNextDay.GetProperty("totalCount").GetInt32());
    }

    [DatabaseFact]
    public async Task A_payout_lists_its_bookings_and_is_visible_only_to_its_provider()
    {
        _world = await BookingTestWorld.CreateAsync(_factory);
        await _world.SetCommissionAsync(10);
        var customer = await _world.CustomerAsync();
        var worker = await _world.WorkerAsync();
        var online = await CompletedJobAsync(customer, worker, "Online", "10:00");
        await PayOnlineAsync(customer, online);
        await SaveAccountAsync(worker.Account, null);
        await AcceptAccountsAsync(worker.Provider.Id);
        var payoutId = await PayOutAsync(worker.Provider.Id, online, 540);
        var company = await _world.CompanyAsync(freeMembers: 0);

        var list = await Json(await _client.Get(worker.Account, Payouts));
        var detail = await Json(await _client.Get(worker.Account, $"{Payouts}/{payoutId}"));
        var earnings = await Json(await _client.Get(worker.Account, Earnings));
        var summary = await Json(await _client.Get(worker.Account, Summary));
        var byOther = await _client.Get(company.Account, $"{Payouts}/{payoutId}");
        var otherList = await Json(await _client.Get(company.Account, Payouts));

        var item = Assert.Single(list.GetProperty("items").EnumerateArray());
        Assert.Equal("Paid", item.GetProperty("status").GetString());
        Assert.Equal(540m, item.GetProperty("amount").GetDecimal());
        Assert.Equal("4821", item.GetProperty("accountLast4").GetString());
        Assert.Equal(item.GetProperty("grossPayable").GetDecimal() - item.GetProperty("cashCommissionDeducted").GetDecimal()
                     - item.GetProperty("refundRecoveryDeducted").GetDecimal(), item.GetProperty("amount").GetDecimal());
        var line = Assert.Single(detail.GetProperty("lines").EnumerateArray());
        Assert.Equal(540m, line.GetProperty("net").GetDecimal());
        Assert.Equal("IncludedInPayout", earnings.GetProperty("items")[0].GetProperty("payoutStatus").GetString());
        Assert.NotEqual(JsonValueKind.Null, earnings.GetProperty("items")[0].GetProperty("payoutDate").ValueKind);
        Assert.Equal(0m, summary.GetProperty("nextPayout").GetProperty("estimatedAmount").GetDecimal());
        Assert.Equal(HttpStatusCode.NotFound, byOther.StatusCode);
        Assert.Empty(otherList.GetProperty("items").EnumerateArray());
    }

    [DatabaseFact]
    public async Task Bad_ranges_and_company_members_are_refused()
    {
        _world = await BookingTestWorld.CreateAsync(_factory);
        var worker = await _world.WorkerAsync();
        var company = await _world.CompanyAsync(freeMembers: 0);
        var member = await _world.MemberAsync(company, "Bikash Rai");

        var backwards = await _client.Get(worker.Account, Earnings + "?from=2026-12-10&to=2026-12-01");
        var tooLong = await _client.Get(worker.Account, Summary + "?from=2025-01-01&to=2026-12-01");
        var memberEarnings = await _client.Get(member, Earnings);
        var memberAccount = await _client.Get(member, PayoutAccountUrl);
        var memberCompany = await _client.Get(member, "/api/v1/company/earnings");
        var workerCompany = await _client.Get(worker.Account, "/api/v1/company/reports");
        var noAccount = await _client.Get(worker.Account, PayoutAccountUrl);
        var empty = await Json(await _client.Get(worker.Account, Payouts));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, backwards.StatusCode);
        Assert.Equal("DATE_RANGE_INVALID", await Code(backwards));
        Assert.Equal("DATE_RANGE_INVALID", await Code(tooLong));
        Assert.Equal(HttpStatusCode.Forbidden, memberEarnings.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, memberAccount.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, memberCompany.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, workerCompany.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, noAccount.StatusCode);
        Assert.Equal("PAYOUT_ACCOUNT_MISSING", await Code(noAccount));
        Assert.Empty(empty.GetProperty("items").EnumerateArray());
    }

    [DatabaseFact]
    public async Task The_payout_account_is_encrypted_masked_and_reviewed_before_use()
    {
        _world = await BookingTestWorld.CreateAsync(_factory);
        var worker = await _world.WorkerAsync();
        var account = new
        {
            method = "BankTransfer", accountHolderName = "Hari Thapa", bankOrWalletName = "Nabil Bank",
            branchName = "Kupondole", accountNumber = FullNumber,
        };

        var noHeader = await _client.SendAsync(worker.Account, HttpMethod.Put, PayoutAccountUrl, account, idempotencyKey: true);
        var letters = await _client.SendAsync(worker.Account, HttpMethod.Put, PayoutAccountUrl,
            account with { accountNumber = "12AB5678" }, idempotencyKey: true, headers: FirstTime());
        var wallet = await _client.SendAsync(worker.Account, HttpMethod.Put, PayoutAccountUrl,
            account with { method = "Wallet" }, idempotencyKey: true, headers: FirstTime());
        var first = await _client.SendAsync(worker.Account, HttpMethod.Put, PayoutAccountUrl, account,
            idempotencyKey: true, headers: FirstTime());
        var firstText = await first.Content.ReadAsStringAsync();
        var read = await _client.Get(worker.Account, PayoutAccountUrl);
        var etag = read.Headers.ETag?.Tag;
        var view = await Json(read);
        var stale = await _client.SendAsync(worker.Account, HttpMethod.Put, PayoutAccountUrl, account,
            idempotencyKey: true, ifMatch: "\"Lstale\"");

        Assert.Equal(HttpStatusCode.PreconditionRequired, noHeader.StatusCode);
        Assert.Equal("INVALID_FORMAT", await FieldCode(letters, "accountNumber"));
        Assert.Equal("INVALID_VALUE", await FieldCode(wallet, "method"));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var saved = JsonDocument.Parse(firstText).RootElement;
        Assert.Equal("PendingReview", saved.GetProperty("pending").GetProperty("status").GetString());
        Assert.Equal("•••• 4821", saved.GetProperty("pending").GetProperty("accountNumberMasked").GetString());
        Assert.True(saved.GetProperty("pending").GetProperty("holderNameMismatch").GetBoolean()); // verified name differs
        Assert.False(string.IsNullOrEmpty(saved.GetProperty("warning").GetString()));
        Assert.DoesNotContain(FullNumber, firstText);
        Assert.NotNull(etag);
        Assert.Equal(JsonValueKind.Null, view.GetProperty("active").ValueKind);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);

        // Accepted, then changed: the accepted account stays in use while the new one waits for review.
        await AcceptAccountsAsync(worker.Provider.Id);
        var afterAccept = await _client.Get(worker.Account, PayoutAccountUrl);
        var changed = await _client.SendAsync(worker.Account, HttpMethod.Put, PayoutAccountUrl,
            account with { accountNumber = "99887766551234", accountHolderName = "Test Worker" },
            idempotencyKey: true, ifMatch: afterAccept.Headers.ETag?.Tag);
        var both = await Json(await _client.Get(worker.Account, PayoutAccountUrl));

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal("•••• 4821", both.GetProperty("active").GetProperty("accountNumberMasked").GetString());
        Assert.Equal("•••• 1234", both.GetProperty("pending").GetProperty("accountNumberMasked").GetString());
        Assert.False(both.GetProperty("pending").GetProperty("holderNameMismatch").GetBoolean());

        var rows = await _factory.WithDbValueAsync(db => db.Set<PayoutAccount>().AsNoTracking()
            .Where(a => a.ProviderId == worker.Provider.Id).OrderBy(a => a.Id).ToListAsync());
        var protector = _factory.Services.GetRequiredService<IAccountNumberProtector>();
        Assert.Equal([PayoutAccountStatus.Active, PayoutAccountStatus.PendingReview], rows.Select(r => r.Status));
        Assert.Equal(FullNumber, protector.Unprotect(rows[0].AccountNumberEncrypted));
        Assert.DoesNotContain(FullNumber, Encoding.UTF8.GetString(rows[0].AccountNumberEncrypted));
        var audits = await _factory.WithDbValueAsync(db => db.Set<AuditLog>().AsNoTracking()
            .Where(a => a.Action == "payout-account.change" && a.ActorUserId == worker.Account.UserId).ToListAsync());
        Assert.Equal(2, audits.Count);
        Assert.All(audits, a => Assert.DoesNotContain(FullNumber, a.AfterJson ?? ""));
        Assert.DoesNotContain(_factory.Logs.Lines, l => l.Contains(FullNumber, StringComparison.Ordinal));
    }

    [DatabaseFact]
    public async Task Company_admins_see_earnings_with_the_member_and_simple_reports()
    {
        _world = await BookingTestWorld.CreateAsync(_factory);
        await _world.SetCommissionAsync(10);
        var customer = await _world.CustomerAsync();
        var company = await _world.CompanyAsync(freeMembers: 0);
        var bikash = await _world.MemberAsync(company, "Bikash Rai");
        var bookingId = await _client.BookAsync(customer,
            _world.Request(customer, company, await _world.TomorrowAsync(), expectedTotal: 700));
        await _client.Post(company.Account, Booking(bookingId) + "/accept", new { });
        await _client.Post(company.Account, Booking(bookingId) + "/assign", new { memberUserId = bikash.PublicId });
        await WorkUntilSubmittedAsync(customer, bikash, bookingId);
        var code = (await Json(await _client.Get(customer.Account, Booking(bookingId) + "/otp/completion")))
            .GetProperty("code").GetString();
        var completed = await _client.Post(bikash, Booking(bookingId) + "/verify-completion", new { code });

        var earnings = await Json(await _client.Get(company.Account, "/api/v1/company/earnings"));
        var forBikash = await Json(await _client.Get(company.Account, $"/api/v1/company/earnings?memberId={bikash.PublicId}"));
        var forNobody = await Json(await _client.Get(company.Account, $"/api/v1/company/earnings?memberId={Guid.NewGuid()}"));
        var reports = await Json(await _client.Get(company.Account, "/api/v1/company/reports"));

        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        var row = Assert.Single(earnings.GetProperty("items").EnumerateArray());
        Assert.Equal(bikash.PublicId.ToString(), row.GetProperty("member").GetProperty("publicId").GetString());
        Assert.Equal(row.GetProperty("net").GetDecimal(), earnings.GetProperty("summary").GetProperty("net").GetDecimal());
        Assert.Equal(1, forBikash.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, forNobody.GetProperty("totalCount").GetInt32());
        var jobs = Assert.Single(reports.GetProperty("jobsCompletedByMember").EnumerateArray());
        Assert.Equal(1, jobs.GetProperty("completed").GetInt32());
        Assert.Equal(0, reports.GetProperty("cancellationsByCompany").GetInt32());
        Assert.Equal(0, reports.GetProperty("ratingCount").GetInt32());
        Assert.NotEqual(JsonValueKind.Null, reports.GetProperty("medianAcceptMinutes").ValueKind);
    }

    // ---------- helpers ----------

    private DateOnly Today() =>
        DateOnly.FromDateTime(_factory.Clock.UtcNow.UtcDateTime.AddHours(5).AddMinutes(45));

    private static Dictionary<string, string> FirstTime() => new() { ["If-None-Match"] = "*" };

    private async Task SaveAccountAsync(TestAccount account, string? ifMatch)
    {
        var saved = await _client.SendAsync(account, HttpMethod.Put, PayoutAccountUrl, new
        {
            method = "BankTransfer", accountHolderName = "Hari Thapa", bankOrWalletName = "Nabil Bank",
            branchName = "Kupondole", accountNumber = FullNumber,
        }, idempotencyKey: true, ifMatch: ifMatch, headers: ifMatch is null ? FirstTime() : null);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
    }

    /// <summary>What the admin review (step 9.6) will do: the waiting account becomes the one in use.</summary>
    private Task AcceptAccountsAsync(long providerId) =>
        _factory.WithDbAsync(async db =>
        {
            var rows = await db.Set<PayoutAccount>().Where(a => a.ProviderId == providerId).ToListAsync();
            foreach (var active in rows.Where(a => a.Status == PayoutAccountStatus.Active))
            {
                active.Status = PayoutAccountStatus.Replaced;
            }

            await db.SaveChangesAsync();
            rows.Where(a => a.Status == PayoutAccountStatus.PendingReview).MaxBy(a => a.Id)!.Status =
                PayoutAccountStatus.Active;
            await db.SaveChangesAsync();
        });

    /// <summary>What a weekly payout (step 9.6) will write: the run, the payout and L-9 on the booking's line.</summary>
    private async Task<Guid> PayOutAsync(long providerId, string bookingId, decimal amount)
    {
        var today = Today();
        var periodStart = today.AddDays(-7 - (((int)today.DayOfWeek - (int)DayOfWeek.Friday + 7) % 7));
        var accountId = await _factory.WithDbValueAsync(db => db.Set<PayoutAccount>()
            .Where(a => a.ProviderId == providerId && a.Status == PayoutAccountStatus.Active).Select(a => a.Id).SingleAsync());
        var booking = await _factory.WithDbValueAsync(db => db.Set<Booking>().AsNoTracking()
            .SingleAsync(b => b.PublicId == Guid.Parse(bookingId)));
        var run = new PayoutRun { PeriodStart = periodStart, PeriodEnd = periodStart.AddDays(6), Status = PayoutRunStatus.Draft };
        var payout = new Payout
        {
            ProviderId = providerId, PayoutAccountId = accountId, GrossPayable = amount, Amount = amount,
            Status = PayoutStatus.Paid, TransferRef = "NIBL-88213", PaidAt = _factory.Clock.UtcNow.UtcDateTime,
        };
        await _factory.WithDbAsync(async db =>
        {
            db.Add(run);
            await db.SaveChangesAsync();
            payout.PayoutRunId = run.Id;
            db.Add(payout);
            await db.SaveChangesAsync();
        });

        using var scope = _factory.Services.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<Ledger>();
        await ledger.PostAsync(new LedgerJournal("L-9 payout") { BookingId = booking.Id, PayoutId = payout.Id }
            .Debit(LedgerAccountType.ProviderPayable, amount, providerId).Credit(LedgerAccountType.PlatformBank, amount), default);
        await scope.ServiceProvider.GetRequiredService<IAppDbContext>().SaveChangesAsync(default);
        return payout.PublicId;
    }

    private async Task<decimal> OwedInLedgerAsync(long providerId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<Ledger>()
            .BalanceAsync(LedgerAccountType.ProviderCashCommissionDue, providerId, default);
    }

    private async Task PayOnlineAsync(TestCustomer customer, string bookingId)
    {
        var started = await Json(await _client.Post(customer.Account, "/api/v1/payments/initiate",
            new { bookingId, purpose = "BookingPayment", returnUrl = ReturnUrl }));
        var checkoutId = started.GetProperty("launch").GetProperty("url").GetString()!.Split('/')[^1];
        _factory.Services.GetRequiredService<TestPaymentGateway>().Finish(checkoutId, "pay");
        var verified = await Json(await _client.Post(customer.Account,
            $"/api/v1/payments/{started.GetProperty("paymentPublicId").GetString()}/verify",
            new { attemptId = started.GetProperty("attemptId").GetString() }));
        Assert.Equal("Paid", verified.GetProperty("status").GetString());
    }

    private async Task<string> CompletedJobAsync(TestCustomer customer, TestProvider worker, string method, string time)
    {
        var bookingId = await SubmittedJobAsync(customer, worker, method, time);
        var code = (await Json(await _client.Get(customer.Account, Booking(bookingId) + "/otp/completion")))
            .GetProperty("code").GetString();
        var completed = await _client.Post(worker.Account, Booking(bookingId) + "/verify-completion", new { code });
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        return bookingId;
    }

    private async Task<string> SubmittedJobAsync(TestCustomer customer, TestProvider worker, string method, string time)
    {
        var request = JsonSerializer.SerializeToElement(_world!.Request(customer, worker, await _world.TomorrowAsync(time)));
        var body = JsonSerializer.Deserialize<Dictionary<string, object?>>(request.GetRawText())!;
        body["paymentMethod"] = method;
        var bookingId = await _client.BookAsync(customer, body);
        Assert.Equal(HttpStatusCode.OK, (await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { })).StatusCode);
        await WorkUntilSubmittedAsync(customer, worker.Account, bookingId);
        return bookingId;
    }

    private async Task WorkUntilSubmittedAsync(TestCustomer customer, TestAccount worker, string bookingId)
    {
        await _client.Post(worker, Booking(bookingId) + "/start-travel", new { });
        var code = (await Json(await _client.Get(customer.Account, Booking(bookingId) + "/otp/arrival")))
            .GetProperty("code").GetString();
        await _client.Post(worker, Booking(bookingId) + "/verify-arrival", new { code });
        await _client.Post(worker, Booking(bookingId) + "/start-work", new { });
        var submitted = await _client.Post(worker, Booking(bookingId) + "/submit-work", new { notes = "Fixed the tap." });
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
    }
}
