using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Payments;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Infrastructure.Payments;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Payments;

/// <summary>
/// The daily comparison with the payment company's report and correcting by reversal (step 9.7, D-111). The test
/// company's report is seeded per test; real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class ReconciliationTests : IDisposable
{
    private const string Reconciliation = "/api/v1/admin/payments/reconciliation";
    private const string ReturnUrl = "http://localhost:5173/bookings/pay-return";
    private static readonly object Reason = new { text = "Checked against the company's settlement report." };

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;
    private BookingTestWorld? _world;
    private TestCustomer? _customer;

    public ReconciliationTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private TestPaymentGateway Gateway => _factory.Services.GetRequiredService<TestPaymentGateway>();

    [DatabaseFact]
    public async Task The_report_is_compared_once_and_each_difference_becomes_one_exception()
    {
        var reconciler = await TestAccounts.StaffAsync(_factory, "payments.view", "payments.reconcile");
        var viewer = await TestAccounts.StaffAsync(_factory, "payments.view");
        Gateway.KnownSinceUtc = DateTime.MinValue;
        var worker = await WorkerAsync();
        var matching = await PaidOnlineAsync(worker, "09:00");
        var missing = await PaidOnlineAsync(worker, "11:00");
        var different = await PaidOnlineAsync(worker, "13:00");
        var unverified = await PaidAtCompanyOnlyAsync(worker, "15:00");
        var today = Today();
        Gateway.ChangeInReport(missing.TransactionId, null);
        Gateway.ChangeInReport(different.TransactionId, 550);
        Gateway.AddToReport(today, new GatewayReportLine("TGT-NEVERHEARDOF01", null, 999, "Completed"));
        Gateway.ReportsNotReady.Add(today.AddDays(-1));

        var byViewer = await Run(viewer, today);
        var future = await Run(reconciler, today.AddDays(1));
        var notReady = await Json(await Run(reconciler, today.AddDays(-1)));
        var first = await Run(reconciler, today);
        var firstBody = await Json(first);
        var second = await Json(await Run(reconciler, today));
        var list = await Json(await _client.Get(viewer, $"{Reconciliation}?date={Day(today)}&pageSize=100"));
        var ours = list.GetProperty("items").EnumerateArray()
            .Where(i => i.TryGetProperty("paymentPublicId", out var p) && p.ValueKind == JsonValueKind.String
                        && new[] { matching.PaymentId, missing.PaymentId, different.PaymentId }
                            .Contains(Guid.Parse(p.GetString()!)))
            .ToList();

        Assert.Equal(HttpStatusCode.Forbidden, byViewer.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, future.StatusCode);
        Assert.False(notReady.GetProperty("reportReceived").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.True(firstBody.GetProperty("reportReceived").GetBoolean());
        Assert.True(firstBody.GetProperty("matched").GetInt32() >= 1);
        Assert.Equal(firstBody.GetProperty("exceptions").GetInt32(), second.GetProperty("exceptions").GetInt32());

        // One missing, one amount mismatch, one matching → exactly two exceptions (§11 test).
        Assert.Equal(2, ours.Count);
        var gone = ours.Single(i => i.GetProperty("paymentPublicId").GetString() == missing.PaymentId.ToString());
        var mismatch = ours.Single(i => i.GetProperty("paymentPublicId").GetString() == different.PaymentId.ToString());
        Assert.Equal("MissingAtProvider", gone.GetProperty("type").GetString());
        Assert.Equal("AmountMismatch", mismatch.GetProperty("type").GetString());
        Assert.Equal(-50m, mismatch.GetProperty("difference").GetDecimal());
        Assert.Equal(different.TransactionId, mismatch.GetProperty("providerTxnRef").GetString());
        Assert.StartsWith("WM-", mismatch.GetProperty("bookingNumber").GetString());

        var all = list.GetProperty("items").EnumerateArray().ToList();
        Assert.Contains(all, i => i.GetProperty("type").GetString() == "MissingOnPlatform"
                                  && i.GetProperty("providerTxnRef").GetString() == "TGT-NEVERHEARDOF01");
        Assert.Contains(all, i => i.GetProperty("type").GetString() == "StatusMismatch"
                                  && i.GetProperty("paymentPublicId").GetString() == unverified.ToString());

        // The job's to-do list: yesterday's report was not ready, so yesterday is still to do.
        using var scope = _factory.Services.CreateScope();
        var days = await scope.ServiceProvider.GetRequiredService<ReconciliationService>().DaysToRunAsync(3, default);
        Assert.Contains(today.AddDays(-1), days);
    }

    [DatabaseFact]
    public async Task A_wrong_amount_is_corrected_by_reversal_and_the_original_entries_stay()
    {
        var reconciler = await TestAccounts.StaffAsync(_factory, "payments.view", "payments.reconcile");
        Gateway.KnownSinceUtc = DateTime.MinValue;
        var worker = await WorkerAsync();
        var different = await PaidOnlineAsync(worker, "09:00");
        var other = await PaidOnlineAsync(worker, "11:00");
        var today = Today();
        Gateway.ChangeInReport(different.TransactionId, 550);
        Gateway.AddToReport(today, new GatewayReportLine("TGT-STRANGER000002", null, 120, "Completed"));
        Assert.Equal(HttpStatusCode.OK, (await Run(reconciler, today)).StatusCode);

        var list = await Json(await _client.Get(reconciler, $"{Reconciliation}?status=Open&pageSize=100"));
        var item = list.GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("paymentPublicId").ValueKind == JsonValueKind.String
                         && i.GetProperty("paymentPublicId").GetString() == different.PaymentId.ToString());
        var stranger = list.GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("providerTxnRef").GetString() == "TGT-STRANGER000002");
        var url = $"{Reconciliation}/{item.GetProperty("exceptionPublicId").GetString()}/resolve";
        var clearing = await JournalAsync(different.PaymentId, "L-2");
        var otherJournal = await JournalAsync(other.PaymentId, "L-2");
        var entriesBefore = await EntriesAsync(clearing);

        object Correct(Guid journal, decimal amount) => new
        {
            resolution = "CorrectWithReversal", reversal = new { journalId = journal, correctAmount = amount },
            reason = new { text = "The company settled Rs 550; its Rs 50 fee was not passed to the customer." },
        };

        var noVersion = await _client.Post(reconciler, url, Correct(clearing, 550));
        var wrongJournal = await Resolve(reconciler, url, Correct(otherJournal, 550), item);
        var sameAmount = await Resolve(reconciler, url, Correct(clearing, 600), item);
        var corrected = await Resolve(reconciler, url, Correct(clearing, 550), item);
        var correctedBody = await Json(corrected);
        var again = await Resolve(reconciler, url, Correct(clearing, 550), item);
        var strangerFix = await Resolve(reconciler,
            $"{Reconciliation}/{stranger.GetProperty("exceptionPublicId").GetString()}/resolve",
            Correct(clearing, 500), stranger);
        var strangerClosed = await Resolve(reconciler,
            $"{Reconciliation}/{stranger.GetProperty("exceptionPublicId").GetString()}/resolve",
            new { resolution = "MatchedNoChange", reason = Reason }, stranger);

        Assert.Equal((HttpStatusCode)428, noVersion.StatusCode);
        Assert.Equal("RESOLUTION_NOT_ALLOWED", await Code(wrongJournal));
        Assert.Equal("NO_CHANGE", await FieldCode(sameAmount, "reversal.correctAmount"));
        Assert.Equal(HttpStatusCode.OK, corrected.StatusCode);
        Assert.Equal(2, correctedBody.GetProperty("journalsPosted").GetArrayLength()); // L-11 + corrected L-2
        Assert.Equal("ALREADY_IN_STATE", await Code(again));
        Assert.Equal("RESOLUTION_NOT_ALLOWED", await Code(strangerFix));
        Assert.Equal(HttpStatusCode.OK, strangerClosed.StatusCode);

        // The original lines are untouched; the payment's clearing is now 550 and 50 is still owed by the customer.
        Assert.Equal(entriesBefore, await EntriesAsync(clearing));
        Assert.Equal(550m, await NetAsync(different.PaymentId, LedgerAccountType.PaymentClearing));
        Assert.Equal(50m, await NetAsync(different.PaymentId, LedgerAccountType.CustomerReceivable));
        await _factory.WithDbAsync(async db =>
        {
            var unbalanced = await db.Set<LedgerEntry>().Where(e => e.PaymentId != null)
                .GroupBy(e => e.JournalId).CountAsync(g => g.Sum(e => e.Debit) != g.Sum(e => e.Credit));
            Assert.Equal(0, unbalanced);
        });
    }

    // ---------- helpers ----------

    private Task<HttpResponseMessage> Run(TestAccount staff, DateOnly day) =>
        _client.Post(staff, $"{Reconciliation}/run", new { date = Day(day) });

    private async Task<HttpResponseMessage> Resolve(TestAccount staff, string url, object body, JsonElement item)
    {
        var id = item.GetProperty("exceptionPublicId").GetString();
        var fresh = await Json(await _client.Get(staff, $"{Reconciliation}?pageSize=100"));
        var etag = fresh.GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("exceptionPublicId").GetString() == id).GetProperty("etag").GetString();
        return await _client.SendAsync(staff, HttpMethod.Post, url, body, idempotencyKey: true, ifMatch: etag);
    }

    private DateOnly Today() => DateOnly.FromDateTime(_factory.Clock.UtcNow.UtcDateTime.AddHours(5).AddMinutes(45));

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private Task<Guid> JournalAsync(Guid paymentId, string kind) =>
        _factory.WithDbValueAsync(db => (from e in db.Set<LedgerEntry>()
                                         join p in db.Set<Payment>() on e.PaymentId equals p.Id
                                         where p.PublicId == paymentId && e.Description.StartsWith(kind)
                                         select e.JournalId).FirstAsync());

    private Task<string> EntriesAsync(Guid journalId) =>
        _factory.WithDbValueAsync(async db => string.Join(";", await db.Set<LedgerEntry>()
            .Where(e => e.JournalId == journalId).OrderBy(e => e.Id)
            .Select(e => e.Id + ":" + e.Debit + ":" + e.Credit).ToListAsync()));

    private Task<decimal> NetAsync(Guid paymentId, LedgerAccountType type) =>
        _factory.WithDbValueAsync(db => (from e in db.Set<LedgerEntry>()
                                         join a in db.Set<LedgerAccount>() on e.AccountId equals a.Id
                                         join p in db.Set<Payment>() on e.PaymentId equals p.Id
                                         where p.PublicId == paymentId && a.AccountType == type
                                         select e.Debit - e.Credit).SumAsync());

    private async Task<TestProvider> WorkerAsync()
    {
        _world = await BookingTestWorld.CreateAsync(_factory);
        await _world.SetCommissionAsync(10);
        _customer = await _world.CustomerAsync();
        return await _world.WorkerAsync();
    }

    /// <summary>A finished job paid online and confirmed by the platform; returns the item and the company's id.</summary>
    private async Task<(Guid PaymentId, string TransactionId)> PaidOnlineAsync(TestProvider worker, string time)
    {
        var (paymentId, attemptId, checkoutId) = await StartPaymentAsync(worker, time);
        Gateway.Finish(checkoutId, "pay");
        var verified = await Json(await _client.Post(_customer!.Account, $"/api/v1/payments/{paymentId}/verify",
            new { attemptId }));
        Assert.Equal("Paid", verified.GetProperty("status").GetString());
        var transactionId = await _factory.WithDbValueAsync(db => (from t in db.Set<PaymentTransaction>()
                                                                    join p in db.Set<Payment>() on t.PaymentId equals p.Id
                                                                    where p.PublicId == paymentId && t.GatewayReference != null
                                                                    select t.GatewayReference!).FirstAsync());
        return (paymentId, transactionId);
    }

    /// <summary>Paid at the company, but the platform never checked (the customer closed the app).</summary>
    private async Task<Guid> PaidAtCompanyOnlyAsync(TestProvider worker, string time)
    {
        var (paymentId, _, checkoutId) = await StartPaymentAsync(worker, time);
        Gateway.Finish(checkoutId, "pay");
        return paymentId;
    }

    private async Task<(Guid PaymentId, string AttemptId, string CheckoutId)> StartPaymentAsync(TestProvider worker,
        string time)
    {
        var request = JsonSerializer.SerializeToElement(_world!.Request(_customer!, worker, await _world.TomorrowAsync(time)));
        var body = JsonSerializer.Deserialize<Dictionary<string, object?>>(request.GetRawText())!;
        body["paymentMethod"] = "Online";
        var bookingId = await _client.BookAsync(_customer!, body);
        Assert.Equal(HttpStatusCode.OK, (await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { })).StatusCode);
        await _client.Post(worker.Account, Booking(bookingId) + "/start-travel", new { });
        var arrival = (await Json(await _client.Get(_customer!.Account, Booking(bookingId) + "/otp/arrival")))
            .GetProperty("code").GetString();
        await _client.Post(worker.Account, Booking(bookingId) + "/verify-arrival", new { code = arrival });
        await _client.Post(worker.Account, Booking(bookingId) + "/start-work", new { });
        Assert.Equal(HttpStatusCode.OK,
            (await _client.Post(worker.Account, Booking(bookingId) + "/submit-work", new { notes = "Fixed the tap." })).StatusCode);
        var code = (await Json(await _client.Get(_customer.Account, Booking(bookingId) + "/otp/completion")))
            .GetProperty("code").GetString();
        Assert.Equal(HttpStatusCode.OK,
            (await _client.Post(worker.Account, Booking(bookingId) + "/verify-completion", new { code })).StatusCode);
        var started = await Json(await _client.Post(_customer.Account, "/api/v1/payments/initiate",
            new { bookingId, purpose = "BookingPayment", returnUrl = ReturnUrl }));
        return (Guid.Parse(started.GetProperty("paymentPublicId").GetString()!), started.GetProperty("attemptId").GetString()!,
            started.GetProperty("launch").GetProperty("url").GetString()!.Split('/')[^1]);
    }
}
