using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Infrastructure.Payments;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Payments;

/// <summary>
/// Paying online with the test gateway (step 9.3, D-104): Paid only after the server's own check with the payment
/// company, one journal however often the result arrives, failures and cancelled checkouts, a changed amount, signed
/// callbacks, and the refusals. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class OnlinePaymentTests : IDisposable
{
    private const string Initiate = "/api/v1/payments/initiate";
    private const string ReturnUrl = "http://localhost:5173/bookings/pay-return";
    private const string Webhook = "/api/v1/payments/webhook/test-gateway";

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;
    private BookingTestWorld? _world;

    public OnlinePaymentTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    private TestPaymentGateway Gateway => _factory.Services.GetRequiredService<TestPaymentGateway>();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [DatabaseFact]
    public async Task Paid_only_after_the_gateways_own_check_and_written_to_the_books_once()
    {
        var (customer, bookingId) = await CompletedOnlineJobAsync();

        var withAmount = await _client.Post(customer.Account, Initiate,
            new { bookingId, purpose = "BookingPayment", returnUrl = ReturnUrl, amount = 1 });
        var started = await _client.Post(customer.Account, Initiate,
            new { bookingId, purpose = "BookingPayment", returnUrl = ReturnUrl });
        var checkout = await Json(started);
        var paymentId = checkout.GetProperty("paymentPublicId").GetString()!;
        var attemptId = checkout.GetProperty("attemptId").GetString()!;
        var checkoutId = CheckoutIdOf(checkout);
        var secondStart = await _client.Post(customer.Account, Initiate,
            new { bookingId, purpose = "BookingPayment", returnUrl = ReturnUrl });
        var page = await _client.GetAsync(checkout.GetProperty("launch").GetProperty("url").GetString());
        var tooSoon = await Json(await Verify(customer.Account, paymentId, attemptId));

        // The tester pays on the fake page; the browser is sent back to the app with a status the server ignores.
        using var noRedirects = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost"),
        });
        var paid = await noRedirects.PostAsync($"/api/v1/test-gateway/checkout/{checkoutId}/pay", null);
        var verified = await Json(await Verify(customer.Account, paymentId, attemptId));
        var again = await Json(await Verify(customer.Account, paymentId, attemptId));
        var callback = Gateway.Callback(checkoutId)!.Value;
        var callbackAnswer = await PostCallback(callback.Body, callback.Signature);
        var summary = await Json(await _client.Get(customer.Account, Booking(bookingId) + "/payment"));
        var receipt = await Json(await _client.Get(customer.Account, Booking(bookingId) + "/receipt"));

        Assert.Equal(HttpStatusCode.BadRequest, withAmount.StatusCode);
        Assert.Equal(HttpStatusCode.Created, started.StatusCode);
        Assert.Equal(600m, checkout.GetProperty("amount").GetDecimal());
        Assert.Equal("TestGateway", checkout.GetProperty("onlineProvider").GetString());
        Assert.Equal("PAYMENT_VERIFICATION_PENDING", await Code(secondStart));
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("Development only", await page.Content.ReadAsStringAsync());
        Assert.Equal("StillPending", tooSoon.GetProperty("verification").GetString());
        Assert.Equal("Pending", tooSoon.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Redirect, paid.StatusCode);
        Assert.StartsWith(ReturnUrl + "?attemptId=", paid.Headers.Location!.ToString());
        Assert.Equal("Verified", verified.GetProperty("verification").GetString());
        Assert.Equal("Paid", verified.GetProperty("status").GetString());
        Assert.True(verified.GetProperty("receiptAvailable").GetBoolean());
        Assert.Equal("Verified", again.GetProperty("verification").GetString());
        Assert.Equal(HttpStatusCode.OK, callbackAnswer.StatusCode);
        Assert.Equal(["viewReceipt"], Strings(summary.GetProperty("items")[0].GetProperty("allowedActions")));
        Assert.Equal("Online", receipt.GetProperty("payment").GetProperty("method").GetString());
        Assert.StartsWith("TGT-", receipt.GetProperty("payment").GetProperty("transactionReference").GetString());

        var booking = await StoredAsync(bookingId);
        var journals = await JournalsAsync(booking.Id);
        Assert.Equal(2, journals.Count); // L-1 when due, L-2 when paid — not again for the repeat check or callback
        Assert.Contains(journals, j => j.Any(l => l.Description.StartsWith("L-2", StringComparison.Ordinal)));
        var payment = await PaymentAsync(paymentId);
        Assert.NotNull(payment.VerifiedAt);
        Assert.StartsWith("RC-", payment.ReceiptNumber);
        var kinds = await TransactionKindsAsync(payment.Id);
        Assert.Equal(1, kinds.Count(k => k == PaymentTransactionKind.Initiate));
        Assert.Equal(1, kinds.Count(k => k == PaymentTransactionKind.Callback));
    }

    [DatabaseFact]
    public async Task A_success_word_from_the_browser_means_nothing_when_the_gateway_says_it_failed()
    {
        var (customer, bookingId) = await CompletedOnlineJobAsync();
        var checkout = await StartAsync(customer, bookingId);
        var paymentId = checkout.GetProperty("paymentPublicId").GetString()!;
        Gateway.Finish(CheckoutIdOf(checkout), "fail");

        var failed = await Json(await _client.Post(customer.Account, $"/api/v1/payments/{paymentId}/verify", new
        {
            attemptId = checkout.GetProperty("attemptId").GetString(),
            providerReturn = new Dictionary<string, string> { ["status"] = "success" },
        }));
        var retry = await StartAsync(customer, bookingId);
        Gateway.Finish(CheckoutIdOf(retry), "pay");
        var paid = await Json(await Verify(customer.Account, paymentId, retry.GetProperty("attemptId").GetString()!));

        Assert.Equal("Failed", failed.GetProperty("verification").GetString());
        Assert.Equal("Pending", failed.GetProperty("status").GetString());
        Assert.Equal(paymentId, retry.GetProperty("paymentPublicId").GetString()); // same item, second try
        Assert.Equal("Paid", paid.GetProperty("status").GetString());
        var booking = await StoredAsync(bookingId);
        Assert.Equal(2, (await JournalsAsync(booking.Id)).Count);
    }

    [DatabaseFact]
    public async Task A_cancelled_checkout_fails_the_item_and_the_customer_can_try_again_or_pay_cash()
    {
        var (customer, bookingId) = await CompletedOnlineJobAsync();
        var first = await StartAsync(customer, bookingId);
        var firstPayment = first.GetProperty("paymentPublicId").GetString()!;
        Gateway.Finish(CheckoutIdOf(first), "cancel");

        var cancelled = await Json(await Verify(customer.Account, firstPayment, first.GetProperty("attemptId").GetString()!));
        var summary = await Json(await _client.Get(customer.Account, Booking(bookingId) + "/payment"));
        var switched = await Json(await _client.SendAsync(customer.Account, HttpMethod.Put,
            Booking(bookingId) + "/payment-method", new { method = "Cash" }));

        Assert.Equal("Failed", cancelled.GetProperty("status").GetString());
        var shown = Assert.Single(summary.GetProperty("items").EnumerateArray());
        Assert.Equal("Failed", shown.GetProperty("status").GetString());
        Assert.Equal(["payOnline", "switchToCash"], Strings(shown.GetProperty("allowedActions")));
        var item = Assert.Single(switched.GetProperty("items").EnumerateArray());
        Assert.Equal("Pending", item.GetProperty("status").GetString());
        Assert.Equal("Cash", item.GetProperty("method").GetString());
        Assert.NotEqual(firstPayment, item.GetProperty("paymentPublicId").GetString());
        Assert.Equal(PaymentStatus.Failed, (await PaymentAsync(firstPayment)).Status);
    }

    [DatabaseFact]
    public async Task Trying_again_online_after_a_cancelled_checkout_makes_a_new_item()
    {
        var (customer, bookingId) = await CompletedOnlineJobAsync();
        var first = await StartAsync(customer, bookingId);
        Gateway.Finish(CheckoutIdOf(first), "cancel");
        await Verify(customer.Account, first.GetProperty("paymentPublicId").GetString()!,
            first.GetProperty("attemptId").GetString()!);

        var second = await StartAsync(customer, bookingId);
        Gateway.Finish(CheckoutIdOf(second), "pay");
        var paid = await Json(await Verify(customer.Account, second.GetProperty("paymentPublicId").GetString()!,
            second.GetProperty("attemptId").GetString()!));

        Assert.NotEqual(first.GetProperty("paymentPublicId").GetString(),
            second.GetProperty("paymentPublicId").GetString());
        Assert.Equal("Paid", paid.GetProperty("status").GetString());
        var booking = await StoredAsync(bookingId);
        var keys = await _factory.WithDbValueAsync(db => db.Set<Payment>().Where(p => p.BookingId == booking.Id)
            .OrderBy(p => p.Id).Select(p => p.IdempotencyKey).ToListAsync());
        Assert.EndsWith("-BookingPayment-1", keys[0]);
        Assert.EndsWith("-BookingPayment-2", keys[1]);
    }

    [DatabaseFact]
    public async Task A_different_amount_at_the_gateway_is_not_paid_and_is_noted_once_for_review()
    {
        var (customer, bookingId) = await CompletedOnlineJobAsync();
        var checkout = await StartAsync(customer, bookingId);
        var paymentId = checkout.GetProperty("paymentPublicId").GetString()!;
        var attemptId = checkout.GetProperty("attemptId").GetString()!;
        Gateway.Finish(CheckoutIdOf(checkout), "pay-less");

        var first = await Json(await Verify(customer.Account, paymentId, attemptId));
        var second = await Json(await Verify(customer.Account, paymentId, attemptId));

        Assert.Equal("Failed", first.GetProperty("verification").GetString());
        Assert.Equal("Pending", first.GetProperty("status").GetString());
        Assert.Equal("Failed", second.GetProperty("verification").GetString());
        var payment = await PaymentAsync(paymentId);
        var exceptions = await _factory.WithDbValueAsync(db => db.Set<ReconciliationException>()
            .Where(e => e.PaymentId == payment.Id).ToListAsync());
        var exception = Assert.Single(exceptions);
        Assert.Equal(ReconciliationExceptionType.AmountMismatch, exception.ExceptionType);
        Assert.Equal((600m, 500m), (exception.PlatformAmount, exception.GatewayAmount));
        Assert.Single(await JournalsAsync(payment.BookingId)); // only L-1
    }

    [DatabaseFact]
    public async Task Signed_callbacks_mark_it_paid_once_however_often_they_arrive()
    {
        var (customer, bookingId) = await CompletedOnlineJobAsync();
        var checkout = await StartAsync(customer, bookingId);
        var checkoutId = CheckoutIdOf(checkout);
        Gateway.Finish(checkoutId, "pay");
        var callback = Gateway.Callback(checkoutId)!.Value;

        var badSignature = await PostCallback(callback.Body, new string('0', 64));
        var noSignature = await PostCallback(callback.Body, null);
        var answers = new List<HttpStatusCode>();
        for (var i = 0; i < 10; i++)
        {
            answers.Add((await PostCallback(callback.Body, callback.Signature)).StatusCode);
        }

        var unknownBody = JsonSerializer.Serialize(new { checkoutId = "TG-unknown", transactionId = "TGT-NOPE", status = "Completed", amount = 99 });
        var unknown = await PostCallback(unknownBody, Gateway.Sign(unknownBody));
        var unknownAgain = await PostCallback(unknownBody, Gateway.Sign(unknownBody));
        var otherProvider = await _client.PostAsync("/api/v1/payments/webhook/khalti",
            new StringContent(callback.Body, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.Unauthorized, badSignature.StatusCode);
        Assert.Equal("WEBHOOK_SIGNATURE_INVALID", await Code(badSignature));
        Assert.Equal(HttpStatusCode.Unauthorized, noSignature.StatusCode);
        Assert.All(answers, status => Assert.Equal(HttpStatusCode.OK, status));
        Assert.Equal(HttpStatusCode.OK, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.OK, unknownAgain.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherProvider.StatusCode);

        var payment = await PaymentAsync(checkout.GetProperty("paymentPublicId").GetString()!);
        Assert.Equal(PaymentStatus.Paid, payment.Status);
        var kinds = await TransactionKindsAsync(payment.Id);
        Assert.Equal(1, kinds.Count(k => k == PaymentTransactionKind.Callback));
        Assert.Equal(1, kinds.Count(k => k == PaymentTransactionKind.Verify));
        Assert.Equal(2, (await JournalsAsync(payment.BookingId)).Count);
        var missing = await _factory.WithDbValueAsync(db => db.Set<ReconciliationException>()
            .CountAsync(e => e.GatewayReference == "TGT-NOPE"
                             && e.ExceptionType == ReconciliationExceptionType.MissingOnPlatform));
        Assert.Equal(1, missing);
    }

    [DatabaseFact]
    public async Task Online_payment_is_refused_before_completion_for_cash_for_strangers_and_when_the_gateway_is_down()
    {
        _world = await BookingTestWorld.CreateAsync(_factory);
        await _world.SetCommissionAsync(10);
        var customer = await _world.CustomerAsync();
        var stranger = await _world.CustomerAsync("Ram Thapa");
        var worker = await _world.WorkerAsync();
        var bookingId = await AcceptedJobAsync(customer, worker, "Online", "10:00");
        await WorkUntilSubmittedAsync(customer, worker.Account, bookingId);
        var beforeCompletion = await _client.Post(customer.Account, Initiate,
            new { bookingId, purpose = "BookingPayment", returnUrl = ReturnUrl });
        await _client.Post(customer.Account, Booking(bookingId) + "/confirm-completion", new { });

        var badReturn = await _client.Post(customer.Account, Initiate,
            new { bookingId, purpose = "BookingPayment", returnUrl = "https://evil.example/steal" });
        var byStranger = await _client.Post(stranger.Account, Initiate,
            new { bookingId, purpose = "BookingPayment", returnUrl = ReturnUrl });
        var noFee = await _client.Post(customer.Account, Initiate,
            new { bookingId, purpose = "CancellationFee", returnUrl = ReturnUrl });
        Gateway.Down = true;
        var down = await _client.Post(customer.Account, Initiate,
            new { bookingId, purpose = "BookingPayment", returnUrl = ReturnUrl });
        Gateway.Down = false;
        await _client.SendAsync(customer.Account, HttpMethod.Put, Booking(bookingId) + "/payment-method",
            new { method = "Cash" });
        var cash = await _client.Post(customer.Account, Initiate,
            new { bookingId, purpose = "BookingPayment", returnUrl = ReturnUrl });

        Assert.Equal("PAYMENT_NOT_DUE", await Code(beforeCompletion));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badReturn.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, byStranger.StatusCode);
        Assert.Equal("PAYMENT_NOT_DUE", await Code(noFee));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, down.StatusCode);
        Assert.Equal("PAYMENT_PROVIDER_UNAVAILABLE", await Code(down));
        Assert.Equal("PAYMENT_METHOD_IS_CASH", await Code(cash));
        var booking = await StoredAsync(bookingId);
        var item = await _factory.WithDbValueAsync(db => db.Set<Payment>().SingleAsync(p => p.BookingId == booking.Id));
        Assert.Equal(PaymentStatus.Pending, item.Status);
        Assert.Empty(await TransactionKindsAsync(item.Id)); // nothing was started while the gateway was down
    }

    // ---------- helpers ----------

    private static string CheckoutIdOf(JsonElement checkout) =>
        checkout.GetProperty("launch").GetProperty("url").GetString()!.Split('/')[^1];

    private async Task<JsonElement> StartAsync(TestCustomer customer, string bookingId)
    {
        var started = await _client.Post(customer.Account, Initiate,
            new { bookingId, purpose = "BookingPayment", returnUrl = ReturnUrl });
        Assert.Equal(HttpStatusCode.Created, started.StatusCode);
        return await Json(started);
    }

    private Task<HttpResponseMessage> Verify(TestAccount account, string paymentId, string attemptId) =>
        _client.Post(account, $"/api/v1/payments/{paymentId}/verify", new { attemptId });

    private async Task<HttpResponseMessage> PostCallback(string body, string? signature)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Webhook)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        if (signature is not null)
        {
            request.Headers.Add("X-Signature", signature);
        }

        return await _client.SendAsync(request);
    }

    /// <summary>An online booking at 10 % commission, finished with the customer's completion code.</summary>
    private async Task<(TestCustomer Customer, string BookingId)> CompletedOnlineJobAsync()
    {
        _world = await BookingTestWorld.CreateAsync(_factory);
        await _world.SetCommissionAsync(10);
        var customer = await _world.CustomerAsync();
        var worker = await _world.WorkerAsync();
        var bookingId = await AcceptedJobAsync(customer, worker, "Online", "10:00");
        await WorkUntilSubmittedAsync(customer, worker.Account, bookingId);
        var code = (await Json(await _client.Get(customer.Account, Booking(bookingId) + "/otp/completion")))
            .GetProperty("code").GetString();
        var completed = await _client.Post(worker.Account, Booking(bookingId) + "/verify-completion", new { code });
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        return (customer, bookingId);
    }

    private async Task<string> AcceptedJobAsync(TestCustomer customer, TestProvider worker, string paymentMethod,
        string localTime)
    {
        var request = JsonSerializer.SerializeToElement(
            _world!.Request(customer, worker, await _world.TomorrowAsync(localTime)));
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

    private Task<Booking> StoredAsync(string bookingId) =>
        _factory.WithDbValueAsync(db => db.Set<Booking>().AsNoTracking()
            .SingleAsync(b => b.PublicId == Guid.Parse(bookingId)));

    private Task<Payment> PaymentAsync(string paymentId) =>
        _factory.WithDbValueAsync(db => db.Set<Payment>().AsNoTracking()
            .SingleAsync(p => p.PublicId == Guid.Parse(paymentId)));

    private Task<List<PaymentTransactionKind>> TransactionKindsAsync(long paymentId) =>
        _factory.WithDbValueAsync(db => db.Set<PaymentTransaction>().AsNoTracking()
            .Where(t => t.PaymentId == paymentId).OrderBy(t => t.Id).Select(t => t.Kind).ToListAsync());

    private async Task<List<List<LedgerEntry>>> JournalsAsync(long bookingId)
    {
        var lines = await _factory.WithDbValueAsync(db => db.Set<LedgerEntry>().AsNoTracking()
            .Where(e => e.BookingId == bookingId).OrderBy(e => e.Id).ToListAsync());
        return lines.GroupBy(l => l.JournalId).Select(g => g.ToList()).ToList();
    }
}
