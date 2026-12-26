using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Payments;
using WorkerMarketplace.Core.Payments;

namespace WorkerMarketplace.Infrastructure.Payments;

/// <summary>
/// The stand-in payment company used until the owner chooses eSewa or Khalti (D-104). It works only in Development and on the hosted test server,
/// keeps its checkouts in memory, and shows a fake checkout page where the tester chooses what happens: paid, failed,
/// cancelled, or paid with a different amount. It never takes real money. Callbacks are signed with a key made fresh
/// each time the API starts.
/// </summary>
public sealed class TestPaymentGateway(IHostEnvironment environment, IOptions<PaymentOptions> options, IClock clock)
    : IPaymentGateway
{
    public const string Route = "test-gateway";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly ConcurrentDictionary<string, Checkout> _checkouts = new(StringComparer.Ordinal);
    private readonly byte[] _signingKey = RandomNumberGenerator.GetBytes(32);

    public PaymentGateway Name => PaymentGateway.TestGateway;

    /// <summary>Tests switch this on to act as if the company can't be reached.</summary>
    public bool Down { get; set; }

    public bool Enabled => environment.IsDevelopment() || environment.IsHostedTest();

    public Task<GatewayCheckout> StartAsync(GatewayCheckoutRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureReachable();
        var checkoutId = "TG-" + Guid.CreateVersion7().ToString("N");
        var expires = DateTime.UtcNow.AddMinutes(options.Value.CheckoutMinutes);
        _checkouts[checkoutId] = new Checkout(request.AttemptId, request.Amount, request.ReturnUrl, expires);
        var url = $"{options.Value.TestGatewayBaseUrl.TrimEnd('/')}/api/v1/{Route}/checkout/{checkoutId}";
        var payload = JsonSerializer.Serialize(new { checkoutId, request.AttemptId, request.Amount, expiresAtUtc = expires }, Json);
        return Task.FromResult(new GatewayCheckout(checkoutId, "GET", url, new Dictionary<string, string>(), expires,
            payload));
    }

    public Task<GatewayCheck> CheckAsync(string checkoutId, CancellationToken ct)
    {
        EnsureReachable();
        if (!_checkouts.TryGetValue(checkoutId, out var checkout))
        {
            return Task.FromResult(new GatewayCheck(GatewayPaymentState.Failed, null, null,
                JsonSerializer.Serialize(new { checkoutId, status = "NotFound" }, Json)));
        }

        var payload = JsonSerializer.Serialize(new
        {
            checkoutId,
            status = checkout.State.ToString(),
            amount = checkout.PaidAmount,
            transactionId = checkout.TransactionId,
        }, Json);
        return Task.FromResult(new GatewayCheck(checkout.State, checkout.PaidAmount, checkout.TransactionId, payload));
    }

    public GatewayCallback? ReadCallback(string body, string? signature)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (signature is null || !CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(Sign(body)), Encoding.ASCII.GetBytes(signature.Trim().ToLowerInvariant())))
        {
            return null;
        }

        try
        {
            var callback = JsonSerializer.Deserialize<CallbackBody>(body, Json);
            return callback?.CheckoutId is null
                ? null
                : new GatewayCallback(callback.CheckoutId, callback.TransactionId, callback.Status ?? "", callback.Amount,
                    body);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Set by tests: the next refunds are refused by the "company".</summary>
    public bool RefundsFail { get; set; }

    private readonly ConcurrentDictionary<Guid, GatewayRefund> _refunds = new();
    private readonly ConcurrentDictionary<string, decimal> _refunded = new(StringComparer.Ordinal);

    /// <summary>How many refunds the "company" actually made for a transaction (tests: never twice per key).</summary>
    public int RefundCount(string transactionId) =>
        _refunds.Values.Count(r => r.Processed && r.PayloadJson.Contains(transactionId, StringComparison.Ordinal));

    public Task<GatewayRefund> RefundAsync(GatewayRefundRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (Down)
        {
            throw new PaymentGatewayUnavailableException();
        }

        if (_refunds.TryGetValue(request.RefundKey, out var earlier) && earlier.Processed)
        {
            return Task.FromResult(earlier); // same key: the same answer, no second refund
        }

        var paid = _checkouts.Values.FirstOrDefault(c => c.TransactionId == request.TransactionId);
        var already = _refunded.GetValueOrDefault(request.TransactionId);
        var allowed = !RefundsFail && paid?.PaidAmount is { } amount && already + request.Amount <= amount;
        var reference = allowed ? "TGR-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant() : null;
        var answer = new GatewayRefund(allowed, reference, JsonSerializer.Serialize(new
        {
            refundKey = request.RefundKey, transactionId = request.TransactionId, amount = request.Amount,
            status = allowed ? "Refunded" : "Refused", reference,
        }));
        if (allowed)
        {
            _refunded.AddOrUpdate(request.TransactionId, request.Amount, (_, sum) => sum + request.Amount);
        }

        _refunds[request.RefundKey] = answer;
        return Task.FromResult(answer);
    }

    private readonly ConcurrentDictionary<string, decimal?> _reportChanges = new(StringComparer.Ordinal);
    private readonly ConcurrentBag<(DateOnly Day, GatewayReportLine Line)> _reportExtras = [];

    /// <summary>
    /// The test company keeps payments only in memory, so it reports only days that began after it started (an API
    /// restart must not make every earlier payment look missing). Tests move this back.
    /// </summary>
    public DateTime KnownSinceUtc { get; set; } = clock.UtcNow.UtcDateTime;

    /// <summary>Tests: report days that are "not ready yet".</summary>
    public HashSet<DateOnly> ReportsNotReady { get; } = [];

    /// <summary>Tests: the report shows a different amount for a transaction, or leaves it out (null).</summary>
    public void ChangeInReport(string transactionId, decimal? amount) => _reportChanges[transactionId] = amount;

    /// <summary>Tests: the report shows a payment the platform never heard of.</summary>
    public void AddToReport(DateOnly day, GatewayReportLine line) => _reportExtras.Add((day, line));

    /// <summary>Completed checkouts by the Nepal day they were paid, with any changes the tests asked for.</summary>
    public Task<GatewayReport?> ReportAsync(DateOnly day, CancellationToken ct)
    {
        EnsureReachable();
        if (ReportsNotReady.Contains(day) || day.ToDateTime(TimeOnly.MinValue).AddHours(-5).AddMinutes(-45) < KnownSinceUtc)
        {
            return Task.FromResult<GatewayReport?>(null);
        }

        var lines = new List<GatewayReportLine>();
        foreach (var (checkoutId, c) in _checkouts)
        {
            if (c.State != GatewayPaymentState.Completed || c.PaidOn != day)
            {
                continue;
            }

            var amount = _reportChanges.TryGetValue(c.TransactionId!, out var changed) ? changed : c.PaidAmount;
            if (amount is { } shown)
            {
                lines.Add(new GatewayReportLine(c.TransactionId!, checkoutId, shown, "Completed"));
            }
        }

        lines.AddRange(_reportExtras.Where(e => e.Day == day).Select(e => e.Line));
        return Task.FromResult<GatewayReport?>(new GatewayReport(day, lines));
    }

    /// <summary>The signature the gateway puts on a callback (hex HMAC-SHA256 of the body).</summary>
    public string Sign(string body) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(_signingKey, Encoding.UTF8.GetBytes(body)));

    /// <summary>The checkout as the fake page shows it, or null.</summary>
    public (decimal Amount, string State)? Describe(string checkoutId) =>
        _checkouts.TryGetValue(checkoutId, out var c) ? (c.Amount, c.State.ToString()) : null;

    /// <summary>
    /// The tester's choice on the fake page. Returns where the browser goes next: the app's return address with the
    /// checkout and a status word (which the server ignores — it asks <see cref="CheckAsync"/>).
    /// </summary>
    public string? Finish(string checkoutId, string outcome)
    {
        if (!_checkouts.TryGetValue(checkoutId, out var checkout) || checkout.State != GatewayPaymentState.Pending)
        {
            return null;
        }

        var transactionId = "TGT-" + Guid.CreateVersion7().ToString("N")[..16].ToUpperInvariant();
        var paidOn = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime.AddHours(5).AddMinutes(45)); // Nepal day (UTC+5:45)
        var updated = outcome switch
        {
            "pay" => checkout with
            {
                State = GatewayPaymentState.Completed, PaidAmount = checkout.Amount, TransactionId = transactionId,
                PaidOn = paidOn,
            },
            "pay-less" => checkout with
            {
                State = GatewayPaymentState.Completed, PaidAmount = Math.Max(1, checkout.Amount - 100),
                TransactionId = transactionId, PaidOn = paidOn,
            },
            "fail" => checkout with { State = GatewayPaymentState.Failed },
            "cancel" => checkout with { State = GatewayPaymentState.Abandoned },
            _ => null,
        };
        if (updated is null)
        {
            return null;
        }

        _checkouts[checkoutId] = updated;
        var separator = checkout.ReturnUrl.Contains('?', StringComparison.Ordinal) ? "&" : "?";
        var status = outcome is "pay" or "pay-less" ? "success" : outcome;
        return $"{checkout.ReturnUrl}{separator}attemptId={checkout.AttemptId}&checkoutId={checkoutId}&status={status}";
    }

    /// <summary>The callback the gateway would send for a checkout, with its signature (for tests and the page).</summary>
    public (string Body, string Signature)? Callback(string checkoutId)
    {
        if (!_checkouts.TryGetValue(checkoutId, out var c))
        {
            return null;
        }

        var body = JsonSerializer.Serialize(new CallbackBody(checkoutId, c.TransactionId, c.State.ToString(), c.PaidAmount,
            c.AttemptId.ToString()), Json);
        return (body, Sign(body));
    }

    private void EnsureReachable()
    {
        if (!Enabled || Down)
        {
            throw new PaymentGatewayUnavailableException(Enabled
                ? "The test payment company is switched off."
                : "The test payment company works only in Development.");
        }
    }

    private sealed record Checkout(Guid AttemptId, decimal Amount, string ReturnUrl, DateTime ExpiresAt)
    {
        public GatewayPaymentState State { get; init; } = GatewayPaymentState.Pending;
        public decimal? PaidAmount { get; init; }
        public string? TransactionId { get; init; }
        public DateOnly? PaidOn { get; init; }
    }

    private sealed record CallbackBody(string? CheckoutId, string? TransactionId, string? Status, decimal? Amount,
        string? AttemptId);
}
