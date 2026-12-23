using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Notifications;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Payments;

/// <summary>
/// What is owed and cash (step 9.2, D-104): items made by the server on completion and on a fee-paying cancellation,
/// commission at the booking's percent, the worker's cash record and the customer's confirmation, mismatches,
/// switching cash / online, receipts, and the ledger journals each step writes. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class PaymentFlowTests : IDisposable
{
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public PaymentFlowTests()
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
    public async Task Cash_recorded_at_hand_in_and_confirmed_with_completion_is_paid_with_a_receipt()
    {
        var (world, customer, worker, bookingId) = await SubmittedJobAsync("Cash");
        var beforeCompletion = await Json(await _client.Get(customer.Account, PaymentOf(bookingId)));

        var recorded = await Record(worker.Account, bookingId, "BookingPayment", 600);
        var completed = await _client.Post(customer.Account, Booking(bookingId) + "/confirm-completion",
            new { cashAmountConfirmed = 600 });
        var summary = await Json(await _client.Get(customer.Account, PaymentOf(bookingId)));
        var receipt = await Json(await _client.Get(customer.Account, Booking(bookingId) + "/receipt"));

        Assert.Empty(beforeCompletion.GetProperty("items").EnumerateArray());
        var recordedBody = await Json(recorded);
        Assert.Equal(HttpStatusCode.OK, recorded.StatusCode);
        Assert.Equal("Pending", recordedBody.GetProperty("status").GetString());
        Assert.False(recordedBody.GetProperty("differsFromDue").GetBoolean());
        Assert.True(recordedBody.GetProperty("awaitingCustomerConfirmation").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        var item = Assert.Single(summary.GetProperty("items").EnumerateArray());
        Assert.Equal("Paid", item.GetProperty("status").GetString());
        Assert.Equal(600m, item.GetProperty("amountDue").GetDecimal());
        Assert.True(item.GetProperty("receiptAvailable").GetBoolean());
        Assert.Equal(["viewReceipt"], Strings(item.GetProperty("allowedActions")));
        Assert.StartsWith("RC-", receipt.GetProperty("receiptNumber").GetString());
        Assert.Equal("Receipt", receipt.GetProperty("documentType").GetString());
        Assert.Equal(600m, receipt.GetProperty("total").GetDecimal());
        Assert.Equal("Cash", receipt.GetProperty("payment").GetProperty("method").GetString());
        Assert.Equal("Sita Sharma", receipt.GetProperty("customerName").GetString());
        Assert.DoesNotContain("98", receipt.GetProperty("provider").ToString());

        // Books: commission 10 % of 600; L-1 then L-3; the worker keeps their 540 and owes 60.
        var booking = await StoredAsync(bookingId);
        var commission = await _factory.WithDbValueAsync(db => db.Set<Commission>().SingleAsync(c => c.BookingId == booking.Id));
        Assert.Equal((600m, 60m, 540m), (commission.GrossAmount, commission.CommissionAmount, commission.NetAmount));
        Assert.Equal(CommissionCollection.OwedFromCash, commission.CollectionMethod);
        var journals = await JournalsAsync(booking.Id);
        Assert.Equal(2, journals.Count);
        Assert.All(journals, j => Assert.Equal(j.Sum(l => l.Debit), j.Sum(l => l.Credit)));
        Assert.Equal(0m, await ProviderBalanceAsync(booking.ProviderId, LedgerAccountType.ProviderPayable));
        Assert.Equal(60m, await ProviderBalanceAsync(booking.ProviderId, LedgerAccountType.ProviderCashCommissionDue));
        Assert.Equal(0m, await ProviderBalanceAsync(booking.ProviderId, LedgerAccountType.CashHeldByProvider));
        Assert.Contains("payment.cash-recorded", await EventsAsync(bookingId));
        Assert.Contains("payment.paid", await EventsAsync(bookingId));

        // The events become notifications: the customer is asked to confirm, the worker hears it is paid (the
        // customer confirmed it themselves, so they aren't told again).
        while (true)
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            if (await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessDueAsync(default) == 0)
            {
                break;
            }
        }

        var notes = await _factory.WithDbValueAsync(db => db.Set<Notification>().AsNoTracking()
            .Where(n => n.UserId == customer.Account.UserId || n.UserId == worker.Account.UserId)
            .Select(n => new { n.UserId, n.Type }).ToListAsync());
        Assert.Contains(notes, n => n.UserId == customer.Account.UserId && n.Type == "payment.cash-recorded");
        Assert.DoesNotContain(notes, n => n.UserId == customer.Account.UserId && n.Type == "payment.paid");
        Assert.DoesNotContain(notes, n => n.UserId == worker.Account.UserId && n.Type == "payment.cash-recorded");
        Assert.Contains(notes, n => n.UserId == worker.Account.UserId && n.Type == "payment.paid");
        _ = world;
    }

    [DatabaseFact]
    public async Task Different_cash_amounts_go_to_review_with_no_ledger_lines_and_nobody_penalised()
    {
        var (_, customer, worker, bookingId) = await SubmittedJobAsync("Cash");
        await Record(worker.Account, bookingId, "BookingPayment", 600);
        await _client.Post(customer.Account, Booking(bookingId) + "/confirm-completion", new { });

        var confirmed = await Json(await Confirm(customer.Account, bookingId, "BookingPayment", 500));
        var again = await Confirm(customer.Account, bookingId, "BookingPayment", 600);
        var summary = await Json(await _client.Get(customer.Account, PaymentOf(bookingId)));

        Assert.Equal("CashMismatch", confirmed.GetProperty("status").GetString());
        Assert.Equal(600m, confirmed.GetProperty("cashRecordedAmount").GetDecimal());
        Assert.Equal(500m, confirmed.GetProperty("customerConfirmedAmount").GetDecimal());
        Assert.Contains("Nobody is penalised", confirmed.GetProperty("message").GetString());
        Assert.Equal("INVALID_STATE_TRANSITION", await Code(again));
        var item = Assert.Single(summary.GetProperty("items").EnumerateArray());
        Assert.Empty(item.GetProperty("allowedActions").EnumerateArray());
        Assert.False(item.GetProperty("receiptAvailable").GetBoolean());
        var booking = await StoredAsync(bookingId);
        var exception = await _factory.WithDbValueAsync(db => db.Set<ReconciliationException>()
            .SingleAsync(e => db.Set<Payment>().Any(p => p.Id == e.PaymentId && p.BookingId == booking.Id)));
        Assert.Equal(ReconciliationExceptionType.CashMismatch, exception.ExceptionType);
        Assert.Equal(ReconciliationStatus.Open, exception.Status);
        Assert.Equal(600m, exception.PlatformAmount);
        Assert.Single(await JournalsAsync(booking.Id)); // only L-1 (the amount became due)
        Assert.Contains("payment.cash-mismatch", await EventsAsync(bookingId));
    }

    [DatabaseFact]
    public async Task An_online_job_is_owed_after_completion_and_the_customer_can_switch_to_cash()
    {
        var (_, customer, worker, bookingId) = await SubmittedJobAsync("Online");
        var code = (await Json(await _client.Get(customer.Account, Booking(bookingId) + "/otp/completion")))
            .GetProperty("code").GetString();
        await _client.Post(worker.Account, Booking(bookingId) + "/verify-completion", new { code });

        var owed = await Json(await _client.Get(customer.Account, PaymentOf(bookingId)));
        var cashOnOnline = await Record(worker.Account, bookingId, "BookingPayment", 600);
        var noReceipt = await _client.Get(customer.Account, Booking(bookingId) + "/receipt");
        var switched = await _client.SendAsync(customer.Account, HttpMethod.Put, PaymentMethodOf(bookingId),
            new { method = "Cash" });
        var recorded = await Record(worker.Account, bookingId, "BookingPayment", 600);
        var afterRecord = await Json(await _client.Get(customer.Account, PaymentOf(bookingId)));
        var backToOnline = await _client.SendAsync(customer.Account, HttpMethod.Put, PaymentMethodOf(bookingId),
            new { method = "Online" });
        var confirmed = await Json(await Confirm(customer.Account, bookingId, "BookingPayment", 600));
        var paidSwitch = await _client.SendAsync(customer.Account, HttpMethod.Put, PaymentMethodOf(bookingId),
            new { method = "Online" });

        var item = Assert.Single(owed.GetProperty("items").EnumerateArray());
        Assert.Equal("Pending", item.GetProperty("status").GetString());
        Assert.Equal("Online", item.GetProperty("method").GetString());
        Assert.Equal("TestGateway", item.GetProperty("onlineProvider").GetString());
        Assert.Equal(["payOnline", "switchToCash"], Strings(item.GetProperty("allowedActions")));
        Assert.Equal("PAYMENT_METHOD_IS_ONLINE", await Code(cashOnOnline));
        Assert.Equal("RECEIPT_NOT_ISSUED", await Code(noReceipt));
        Assert.Equal(HttpStatusCode.NotFound, noReceipt.StatusCode);
        Assert.Equal(HttpStatusCode.OK, switched.StatusCode);
        Assert.Equal(HttpStatusCode.OK, recorded.StatusCode);
        Assert.Equal(["confirmCash"],
            Strings(afterRecord.GetProperty("items")[0].GetProperty("allowedActions")));
        Assert.Equal("CASH_ALREADY_RECORDED", await Code(backToOnline));
        Assert.Equal("Paid", confirmed.GetProperty("status").GetString());
        Assert.Equal("PAYMENT_ALREADY_PAID", await Code(paidSwitch));

        var booking = await StoredAsync(bookingId);
        Assert.Equal(PaymentMethod.Cash, booking.PaymentMethod);
        var commission = await _factory.WithDbValueAsync(db => db.Set<Commission>().SingleAsync(c => c.BookingId == booking.Id));
        Assert.Equal(CommissionCollection.OwedFromCash, commission.CollectionMethod);
        Assert.Contains("payment.method-changed", await EventsAsync(bookingId));
    }

    [DatabaseFact]
    public async Task A_visit_fee_after_travel_is_owed_without_commission_and_paid_in_cash()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        await world.SetCommissionAsync(10);
        await SetVisitFeeAsync(world, 200);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await AcceptedJobAsync(world, customer, worker, "Cash");
        await _client.Post(worker.Account, Booking(bookingId) + "/start-travel", new { });
        var cancelled = await _client.Post(customer.Account, Booking(bookingId) + "/cancel",
            new { reasonCode = "changed-my-mind", expectedFee = 200 });

        var owed = await Json(await _client.Get(customer.Account, PaymentOf(bookingId)));
        var jobCash = await Record(worker.Account, bookingId, "BookingPayment", 200);
        var recorded = await Record(worker.Account, bookingId, "CancellationFee", 200);
        var confirmed = await Json(await Confirm(customer.Account, bookingId, "CancellationFee", 200));
        var receipt = await Json(await _client.Get(customer.Account, Booking(bookingId) + "/receipt"));

        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        var item = Assert.Single(owed.GetProperty("items").EnumerateArray());
        Assert.Equal("CancellationFee", item.GetProperty("purpose").GetString());
        Assert.Equal(200m, item.GetProperty("amountDue").GetDecimal());
        Assert.Equal(HttpStatusCode.Conflict, jobCash.StatusCode);
        Assert.Equal(HttpStatusCode.OK, recorded.StatusCode);
        Assert.Equal("Paid", confirmed.GetProperty("status").GetString());
        Assert.Equal("CancellationFee", receipt.GetProperty("purpose").GetString());
        Assert.StartsWith("Visit fee for cancelled booking WM-",
            receipt.GetProperty("lines")[0].GetProperty("label").GetString());

        // No commission on a visit fee (FR-PAY-018): L-1v and L-3 with nothing owed back to the platform.
        var booking = await StoredAsync(bookingId);
        Assert.False(await _factory.WithDbValueAsync(db => db.Set<Commission>().AnyAsync(c => c.BookingId == booking.Id)));
        Assert.Equal(2, (await JournalsAsync(booking.Id)).Count);
        Assert.Equal(0m, await ProviderBalanceAsync(booking.ProviderId, LedgerAccountType.ProviderPayable));
        Assert.Equal(0m, await ProviderBalanceAsync(booking.ProviderId, LedgerAccountType.ProviderCashCommissionDue));
    }

    [DatabaseFact]
    public async Task Free_cancellations_owe_nothing()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        await SetVisitFeeAsync(world, 200);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await AcceptedJobAsync(world, customer, worker, "Cash");
        await _client.Post(customer.Account, Booking(bookingId) + "/cancel",
            new { reasonCode = "changed-my-mind", expectedFee = 0 });

        var owed = await Json(await _client.Get(customer.Account, PaymentOf(bookingId)));

        Assert.Empty(owed.GetProperty("items").EnumerateArray());
        var booking = await StoredAsync(bookingId);
        Assert.Empty(await JournalsAsync(booking.Id));
    }

    [DatabaseFact]
    public async Task Cash_steps_are_refused_at_the_wrong_time_twice_or_by_the_wrong_person()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        await world.SetCommissionAsync(10);
        var customer = await world.CustomerAsync();
        var stranger = await world.CustomerAsync("Ram Thapa");
        var worker = await world.WorkerAsync();
        var bookingId = await AcceptedJobAsync(world, customer, worker, "Cash");

        var tooEarly = await Record(worker.Account, bookingId, "BookingPayment", 600);
        await WorkUntilSubmittedAsync(customer, worker.Account, bookingId);
        var confirmTooEarly = await Confirm(customer.Account, bookingId, "BookingPayment", 600);
        var zero = await Record(worker.Account, bookingId, "BookingPayment", 0);
        var oddPurpose = await Record(worker.Account, bookingId, "Tip", 100);
        var fractions = await Record(worker.Account, bookingId, "BookingPayment", 600.005m);
        await _client.Post(customer.Account, Booking(bookingId) + "/confirm-completion", new { });
        var notRecorded = await Confirm(customer.Account, bookingId, "BookingPayment", 600);
        var first = await Record(worker.Account, bookingId, "BookingPayment", 650);
        var second = await Record(worker.Account, bookingId, "BookingPayment", 600);
        var byProvider = await _client.Get(worker.Account, PaymentOf(bookingId));
        var byStranger = await _client.Get(stranger.Account, PaymentOf(bookingId));
        var customerRecords = await Record(customer.Account, bookingId, "BookingPayment", 600);
        await _factory.WithDbAsync(async db =>
        {
            var stored = await db.Set<Booking>().SingleAsync(b => b.PublicId == Guid.Parse(bookingId));
            stored.HasOpenDispute = true;
            await db.SaveChangesAsync();
        });
        var disputed = await Confirm(customer.Account, bookingId, "BookingPayment", 650);
        var paused = await Json(await _client.Get(customer.Account, PaymentOf(bookingId)));

        Assert.Equal("INVALID_STATE_TRANSITION", await Code(tooEarly));
        Assert.Equal("INVALID_STATE_TRANSITION", await Code(confirmTooEarly));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, zero.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, oddPurpose.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, fractions.StatusCode);
        Assert.Equal("CASH_NOT_RECORDED", await Code(notRecorded));
        Assert.True((await Json(first)).GetProperty("differsFromDue").GetBoolean());
        Assert.Equal("CASH_ALREADY_RECORDED", await Code(second));
        Assert.Equal(HttpStatusCode.Forbidden, byProvider.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, byStranger.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, customerRecords.StatusCode);
        Assert.Equal("DISPUTE_OPEN", await Code(disputed));
        Assert.True(paused.GetProperty("paymentActionsPaused").GetBoolean());
        Assert.Empty(paused.GetProperty("items")[0].GetProperty("allowedActions").EnumerateArray());
    }

    [DatabaseFact]
    public async Task The_job_page_shows_what_is_owed_and_whether_cash_can_be_recorded()
    {
        var (_, customer, worker, bookingId) = await SubmittedJobAsync("Cash");
        var job = "/api/v1/provider/jobs/" + bookingId;

        var before = Assert.Single((await Json(await _client.Get(worker.Account, job))).GetProperty("payments").EnumerateArray());
        await Record(worker.Account, bookingId, "BookingPayment", 600);
        var recorded = Assert.Single((await Json(await _client.Get(worker.Account, job))).GetProperty("payments").EnumerateArray());
        await _client.Post(customer.Account, Booking(bookingId) + "/confirm-completion", new { cashAmountConfirmed = 600 });
        var paid = Assert.Single((await Json(await _client.Get(worker.Account, job))).GetProperty("payments").EnumerateArray());

        Assert.Equal(("BookingPayment", "Cash", "Pending", 600m, true), (before.GetProperty("purpose").GetString(),
            before.GetProperty("method").GetString(), before.GetProperty("status").GetString(),
            before.GetProperty("amountDue").GetDecimal(), before.GetProperty("canRecordCash").GetBoolean()));
        Assert.Equal(600m, recorded.GetProperty("cashRecordedAmount").GetDecimal());
        Assert.False(recorded.GetProperty("canRecordCash").GetBoolean());
        Assert.Equal("Paid", paid.GetProperty("status").GetString());
        Assert.Equal(600m, paid.GetProperty("customerConfirmedAmount").GetDecimal());
    }

    [DatabaseFact]
    public async Task Receipt_numbers_are_unique_and_increasing()
    {
        var numbers = new List<long>();
        for (var i = 0; i < 2; i++)
        {
            var (_, customer, worker, bookingId) = await SubmittedJobAsync("Cash", i == 0 ? "10:00" : "13:00");
            await Record(worker.Account, bookingId, "BookingPayment", 600);
            await _client.Post(customer.Account, Booking(bookingId) + "/confirm-completion",
                new { cashAmountConfirmed = 600 });
            var receipt = await Json(await _client.Get(customer.Account, Booking(bookingId) + "/receipt"));
            numbers.Add(long.Parse(receipt.GetProperty("receiptNumber").GetString()![3..],
                System.Globalization.CultureInfo.InvariantCulture));
        }

        Assert.True(numbers[1] > numbers[0]);
    }

    // ---------- helpers ----------

    private BookingTestWorld? _world;

    private static string PaymentOf(string bookingId) => Booking(bookingId) + "/payment";

    private static string PaymentMethodOf(string bookingId) => Booking(bookingId) + "/payment-method";

    private Task<HttpResponseMessage> Record(TestAccount account, string bookingId, string purpose, decimal amount) =>
        _client.Post(account, Booking(bookingId) + "/cash/record", new { purpose, amount });

    private Task<HttpResponseMessage> Confirm(TestAccount account, string bookingId, string purpose, decimal amount) =>
        _client.Post(account, Booking(bookingId) + "/cash/confirm", new { purpose, amount });

    /// <summary>A booking at 10 % commission, worked until the hand-in.</summary>
    private async Task<(BookingTestWorld World, TestCustomer Customer, TestProvider Worker, string BookingId)>
        SubmittedJobAsync(string paymentMethod, string localTime = "10:00")
    {
        if (_world is null)
        {
            _world = await BookingTestWorld.CreateAsync(_factory);
            await _world.SetCommissionAsync(10);
        }
        var customer = await _world.CustomerAsync();
        var worker = await _world.WorkerAsync();
        var bookingId = await AcceptedJobAsync(_world, customer, worker, paymentMethod, localTime);
        await WorkUntilSubmittedAsync(customer, worker.Account, bookingId);
        return (_world, customer, worker, bookingId);
    }

    private async Task<string> AcceptedJobAsync(BookingTestWorld world, TestCustomer customer, TestProvider worker,
        string paymentMethod, string localTime = "10:00")
    {
        var request = JsonSerializer.SerializeToElement(world.Request(customer, worker, await world.TomorrowAsync(localTime)));
        var body = JsonSerializer.Deserialize<Dictionary<string, object?>>(request.GetRawText())!;
        body["paymentMethod"] = paymentMethod;
        var bookingId = await _client.BookAsync(customer, body);
        var accepted = await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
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

    private Task SetVisitFeeAsync(BookingTestWorld world, decimal fee) =>
        _factory.WithDbAsync(async db =>
        {
            var service = await db.Set<Service>().SingleAsync(s => s.PublicId == world.Data.FixedService);
            service.VisitFee = fee;
            await db.SaveChangesAsync();
        });

    private Task<Booking> StoredAsync(string bookingId) =>
        _factory.WithDbValueAsync(db => db.Set<Booking>().AsNoTracking()
            .SingleAsync(b => b.PublicId == Guid.Parse(bookingId)));

    private async Task<List<List<LedgerEntry>>> JournalsAsync(long bookingId)
    {
        var lines = await _factory.WithDbValueAsync(db => db.Set<LedgerEntry>().AsNoTracking()
            .Where(e => e.BookingId == bookingId).OrderBy(e => e.Id).ToListAsync());
        return lines.GroupBy(l => l.JournalId).Select(g => g.ToList()).ToList();
    }

    private Task<decimal> ProviderBalanceAsync(long providerId, LedgerAccountType type) =>
        _factory.WithDbValueAsync(db =>
            (from entry in db.Set<LedgerEntry>()
             join account in db.Set<LedgerAccount>() on entry.AccountId equals account.Id
             where account.ProviderId == providerId && account.AccountType == type
             select entry.Debit - entry.Credit).SumAsync());

    private Task<List<string>> EventsAsync(string bookingId) =>
        _factory.WithDbValueAsync(db => db.Set<OutboxMessage>().AsNoTracking()
            .Where(m => m.PayloadJson.Contains(bookingId)).Select(m => m.MessageType).ToListAsync());
}
