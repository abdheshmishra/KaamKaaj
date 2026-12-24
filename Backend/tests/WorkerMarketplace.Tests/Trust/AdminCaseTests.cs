using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Trust;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Trust;
using WorkerMarketplace.Infrastructure.Payments;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Trust;

/// <summary>
/// Admin and support case handling (§9, §16, step 10.3): queue, detail, assignment and agent scoping, asking for
/// information, reject, resolve with money outcomes (price reduction, refund), rework, recommendations, escalation,
/// chat access and the 48-hour completion follow-up. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class AdminCaseTests : IDisposable
{
    private const string Admin = "/api/v1/admin/cases";
    private const string Support = "/api/v1/support/cases";
    private const string ReturnUrl = "http://localhost:5173/bookings/pay-return";
    private const string Reason = "Photos show the work matches what was agreed.";

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;
    private BookingTestWorld? _world;

    public AdminCaseTests()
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
    public async Task The_queue_lists_a_new_dispute_and_the_detail_keeps_notes_from_the_parties()
    {
        var (customer, _, bookingId, caseId) = await DisputedAtHandInAsync();
        var admin = await TestAccounts.StaffAsync(_factory, "disputes.view", "disputes.resolve");
        var agent = await AgentAsync();
        var number = await NumberOfAsync(bookingId);

        var unassigned = await Json(await _client.Get(admin, $"{Admin}?tab=unassigned&type=Dispute&pageSize=100"));
        var found = await Json(await _client.SendAsync(admin, HttpMethod.Post, $"{Admin}/search", new { q = number }));
        var shortQ = await _client.SendAsync(admin, HttpMethod.Post, $"{Admin}/search", new { q = "C" });
        var badTab = await _client.Get(admin, $"{Admin}?tab=sleeping");
        var asAgent = await _client.Get(agent, Admin);
        var note = await _client.Post(admin, $"{Admin}/{caseId}/notes", new { body = "Called the provider; waiting." });
        var detail = await Json(await _client.Get(admin, $"{Admin}/{caseId}"));
        var mine = await Json(await _client.Get(customer.Account, $"/api/v1/cases/{caseId}"));

        Assert.Contains(caseId, Ids(unassigned));
        Assert.Contains(caseId, Ids(found));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, shortQ.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badTab.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, asAgent.StatusCode);
        Assert.Equal(HttpStatusCode.Created, note.StatusCode);
        Assert.Equal("Open", detail.GetProperty("status").GetString());
        Assert.Equal("The tap still leaks after the repair.", detail.GetProperty("description").GetString());
        Assert.True(detail.GetProperty("paymentsPaused").GetBoolean());
        Assert.Equal(["PriceReduction"], Strings(detail.GetProperty("payment").GetProperty("allowedMoneyOutcomes")));
        Assert.Contains(detail.GetProperty("activity").EnumerateArray(), a => a.GetProperty("kind").GetString() == "InternalNote");
        Assert.Contains("resolve", Strings(detail.GetProperty("allowedActions")));
        Assert.DoesNotContain(mine.GetProperty("messages").EnumerateArray(),
            m => m.GetProperty("body").GetString() == "Called the provider; waiting.");
        Assert.Equal(1, await AuditCountAsync("case.view", caseId));
    }

    [DatabaseFact]
    public async Task An_agent_sees_only_cases_assigned_to_them_and_a_limited_booking_view()
    {
        var (customer, _, _, caseId) = await DisputedAtHandInAsync();
        var admin = await TestAccounts.StaffAsync(_factory, "disputes.view", "cases.assign");
        var mina = await AgentAsync();
        var ravi = await AgentAsync();

        var toCustomer = await Assign(admin, caseId, customer.Account.PublicId);
        var assigned = await Assign(admin, caseId, mina.PublicId);
        var minaList = await Json(await _client.Get(mina, Support));
        var minaDetail = await _client.Get(mina, $"{Support}/{caseId}");
        var minaText = await minaDetail.Content.ReadAsStringAsync();
        var raviDetail = await _client.Get(ravi, $"{Support}/{caseId}");
        var bulk = await Json(await _client.Post(admin, $"{Admin}/assign",
            new { caseIds = new[] { caseId, Guid.NewGuid() }, agentId = ravi.PublicId }));
        var minaAfter = await _client.Get(mina, $"{Support}/{caseId}");

        Assert.Equal("NOT_A_SUPPORT_AGENT", await Code(toCustomer));
        Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
        Assert.Contains(caseId, Ids(minaList));
        Assert.Equal(HttpStatusCode.OK, minaDetail.StatusCode);
        var view = JsonDocument.Parse(minaText).RootElement;
        Assert.Equal("Disputed", view.GetProperty("booking").GetProperty("status").GetString());
        Assert.DoesNotContain("phone", minaText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("addressText", minaText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("documents", minaText, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.NotFound, raviDetail.StatusCode);
        Assert.Equal([caseId.ToString()], Strings(bulk.GetProperty("assigned")));
        Assert.Equal("NOT_FOUND", bulk.GetProperty("failed")[0].GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.NotFound, minaAfter.StatusCode);
    }

    [DatabaseFact]
    public async Task Asking_for_information_waits_for_the_party_and_their_answer_reopens_the_review()
    {
        var (customer, _, _, caseId) = await DisputedAtHandInAsync();
        var admin = await TestAccounts.StaffAsync(_factory, "disputes.view", "disputes.resolve");
        var viewer = await TestAccounts.StaffAsync(_factory, "disputes.view");

        var review = await Json(await _client.Post(admin, $"{Admin}/{caseId}/start-review", new { }));
        var again = await _client.Post(admin, $"{Admin}/{caseId}/start-review", new { });
        var forbidden = await _client.Post(viewer, $"{Admin}/{caseId}/request-info",
            new { to = "Customer", message = "Please send a photo of the leak." });
        var asked = await Json(await _client.Post(admin, $"{Admin}/{caseId}/request-info",
            new { to = "Customer", message = "Please send a photo of the leak." }));
        var seen = await Json(await _client.Get(customer.Account, $"/api/v1/cases/{caseId}"));
        await _client.Post(customer.Account, $"/api/v1/cases/{caseId}/messages", new { body = "It drips every minute." });
        var after = await Json(await _client.Get(admin, $"{Admin}/{caseId}"));

        Assert.Equal("UnderReview", review.GetProperty("status").GetString());
        Assert.Equal("INVALID_STATE_TRANSITION", await Code(again));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal("AwaitingInformation", asked.GetProperty("status").GetString());
        Assert.False(asked.GetProperty("firstResponseRecorded").GetBoolean()); // start-review was the first answer
        Assert.Equal("AwaitingInformation", seen.GetProperty("status").GetString());
        Assert.Contains(seen.GetProperty("messages").EnumerateArray(),
            m => m.GetProperty("body").GetString() == "For the customer: Please send a photo of the leak.");
        Assert.Equal("UnderReview", after.GetProperty("status").GetString());
        Assert.True(await _factory.WithDbValueAsync(db => db.Set<OutboxMessage>().AsNoTracking()
            .AnyAsync(m => m.MessageType == "case.message" && m.PayloadJson.Contains(caseId.ToString()))));
    }

    [DatabaseFact]
    public async Task Rejecting_a_dispute_at_hand_in_completes_the_booking_and_lifts_the_pause()
    {
        var (_, _, bookingId, caseId) = await DisputedAtHandInAsync();
        var admin = await TestAccounts.StaffAsync(_factory, "disputes.view", "disputes.resolve");
        var etag = await ETagAsync(admin, caseId);

        var noReason = await Reject(admin, caseId, new { }, etag);
        var stale = await Reject(admin, caseId, new { reason = new { text = Reason } }, "\"AAAAAAAAAAA=\"");
        var rejected = await Reject(admin, caseId, new { reason = new { text = Reason } }, etag);
        var body = await Json(rejected);
        var twice = await Reject(admin, caseId, new { reason = new { text = Reason } }, await ETagAsync(admin, caseId));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, noReason.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        Assert.Equal("Rejected", body.GetProperty("status").GetString());
        Assert.Equal("Completed", body.GetProperty("bookingStatus").GetString());
        Assert.Equal("AdminManual", body.GetProperty("completionMethod").GetString());
        Assert.False(body.GetProperty("paymentsPaused").GetBoolean());
        Assert.Equal("INVALID_STATE_TRANSITION", await Code(twice));
        var booking = await StoredAsync(bookingId);
        Assert.False(booking.HasOpenDispute);
        var item = await _factory.WithDbValueAsync(db => db.Set<Payment>().AsNoTracking()
            .SingleAsync(p => p.BookingId == booking.Id && p.Purpose == PaymentPurpose.BookingPayment));
        Assert.Equal(PaymentStatus.Pending, item.Status);
        await AssertBalancedAsync(booking.Id);
    }

    [DatabaseFact]
    public async Task A_price_reduction_before_payment_completes_the_booking_at_the_lower_amount()
    {
        var (_, _, bookingId, caseId) = await DisputedAtHandInAsync();
        var admin = await TestAccounts.StaffAsync(_factory, "disputes.view", "disputes.resolve");
        var booking = await StoredAsync(bookingId);
        var due = booking.FinalAmount ?? booking.EstimatedTotal ?? 0;
        var reduce = new { outcome = "PriceReduction", amount = 100m, faultParty = "Provider" };

        var noAction = await Preview(admin, caseId, new[] { new { outcome = "NoAction" }, new { outcome = "ProviderPenalty" } });
        var refund = await Preview(admin, caseId, new[] { new { outcome = "PartialRefund", amount = 100m, faultParty = "Provider" } });
        var noFault = await Preview(admin, caseId, new[] { new { outcome = "PriceReduction", amount = 100m } });
        var tooBig = await Preview(admin, caseId, new[] { new { outcome = "PriceReduction", amount = due, faultParty = "Provider" } });
        var preview = await Json(await Preview(admin, caseId, new object[] { reduce }));
        var resolved = await Resolve(admin, caseId, new object[] { reduce, new { outcome = "ProviderPenalty", details = "Warning recorded." } },
            await ETagAsync(admin, caseId));
        var body = await Json(resolved);
        var again = await Resolve(admin, caseId, new object[] { reduce }, await ETagAsync(admin, caseId));

        Assert.Equal("OUTCOMES_INVALID", await Code(noAction));
        Assert.Equal("OUTCOME_NOT_APPLICABLE", await Code(refund));
        Assert.Equal("VALIDATION_FAILED", await Code(noFault));
        Assert.Equal("OUTCOMES_INVALID", await Code(tooBig));
        Assert.Equal("Completed", preview.GetProperty("finalBookingStatus").GetString());
        Assert.Equal(due - 100m, preview.GetProperty("priceReduction").GetProperty("customerPays").GetDecimal());
        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);
        Assert.Equal("Resolved", body.GetProperty("status").GetString());
        Assert.Equal("Completed", body.GetProperty("finalBookingStatus").GetString());
        Assert.Equal("AdminManual", body.GetProperty("completionMethod").GetString());
        Assert.Equal("INVALID_STATE_TRANSITION", await Code(again));
        var after = await StoredAsync(bookingId);
        Assert.False(after.HasOpenDispute);
        var item = await _factory.WithDbValueAsync(db => db.Set<Payment>().AsNoTracking()
            .SingleAsync(p => p.BookingId == after.Id && p.Purpose == PaymentPurpose.BookingPayment));
        Assert.Equal(due - 100m, item.Amount);
        Assert.Equal(PaymentStatus.Pending, item.Status);
        var commission = await _factory.WithDbValueAsync(db => db.Set<Commission>().AsNoTracking().SingleAsync(c => c.BookingId == after.Id));
        Assert.Equal(due - 100m, commission.GrossAmount);
        Assert.Equal(Math.Round((due - 100m) * 0.10m, 2), commission.CommissionAmount);
        Assert.True(await _factory.WithDbValueAsync(db => db.Set<LedgerEntry>().AsNoTracking()
            .AnyAsync(e => e.BookingId == after.Id && e.Description.StartsWith("L-1p"))));
        await AssertBalancedAsync(after.Id);
        var resolution = await _factory.WithDbValueAsync(db => db.Set<DisputeResolution>().AsNoTracking()
            .SingleAsync(r => r.CaseId == db.Set<SupportCase>().Where(c => c.PublicId == caseId).Select(c => c.Id).First()));
        Assert.Contains("ProviderPenalty: Warning recorded.", resolution.ReasonNote);
        Assert.Equal(2, await _factory.WithDbValueAsync(db => db.Set<DisputeOutcome>().AsNoTracking()
            .CountAsync(o => o.ResolutionId == resolution.Id)));
    }

    [DatabaseFact]
    public async Task A_platform_fault_reduction_keeps_the_provider_share_and_balances()
    {
        var (_, _, bookingId, caseId) = await DisputedAtHandInAsync();
        var admin = await TestAccounts.StaffAsync(_factory, "disputes.view", "disputes.resolve");
        var booking = await StoredAsync(bookingId);
        var due = booking.FinalAmount ?? booking.EstimatedTotal ?? 0;

        var resolved = await Resolve(admin, caseId, new object[] { new { outcome = "PriceReduction", amount = 100m, faultParty = "Platform" } },
            await ETagAsync(admin, caseId));

        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);
        var lines = await LinesAsync(booking.Id, "L-1q");
        var c = Math.Round(due * 0.10m, 2);
        var cd = Math.Round(c * 100m / due, 2, MidpointRounding.AwayFromZero);
        Assert.Equal(due - c, lines.Single(l => l.Credit > 0 && l.ProviderId != null).Credit);
        Assert.Equal(lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
        var commission = await _factory.WithDbValueAsync(db => db.Set<Commission>().AsNoTracking().SingleAsync(x => x.BookingId == booking.Id));
        Assert.Equal(c - cd, commission.CommissionAmount);
        Assert.Equal(due - c, commission.NetAmount);
        await AssertBalancedAsync(booking.Id);
    }

    [DatabaseFact]
    public async Task A_paid_job_disputed_after_completion_is_refunded_and_rework_is_booked()
    {
        var (customer, worker, bookingId, paid) = await PaidOnlineJobAsync();
        var reported = await Json(await _client.Post(customer.Account, Booking(bookingId) + "/report-problem",
            new { categoryCode = "work-not-completed", description = "The tap leaks again since this morning." }));
        var caseId = reported.GetProperty("case").GetProperty("publicId").GetGuid();
        var admin = await TestAccounts.StaffAsync(_factory, "disputes.view", "disputes.resolve");
        var target = DateOnly.FromDateTime(_factory.Clock.UtcNow.UtcDateTime.AddDays(3));

        var tooMuch = await Preview(admin, caseId, new[] { new { outcome = "PartialRefund", amount = paid + 1, faultParty = "Provider" } });
        var reduce = await Preview(admin, caseId, new[] { new { outcome = "PriceReduction", amount = 100m, faultParty = "Provider" } });
        var noRework = await Preview(admin, caseId, new[] { new { outcome = "Rework" } });
        var preview = await Json(await Preview(admin, caseId, new[] { new { outcome = "PartialRefund", amount = 200m, faultParty = "Provider" } }));
        var resolved = await _client.SendAsync(admin, HttpMethod.Post, $"{Admin}/{caseId}/resolve", new
        {
            outcomes = new object[]
            {
                new { outcome = "PartialRefund", amount = 200m, faultParty = "Provider" },
                new { outcome = "Rework" },
            },
            rework = new { note = "Replace the washer properly.", targetDate = target.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) },
            reasonToParties = "The leak came back; Rs. 200 is refunded and the worker will return.",
            internalNote = "Provider agreed on the phone.",
        }, idempotencyKey: true, ifMatch: await ETagAsync(admin, caseId));
        var body = await Json(resolved);

        Assert.Equal("REFUND_EXCEEDS_REFUNDABLE", await Code(tooMuch));
        Assert.Equal("OUTCOME_NOT_APPLICABLE", await Code(reduce));
        Assert.Equal("VALIDATION_FAILED", await Code(noRework)); // rework needs a note and a day
        Assert.Equal(180m, preview.GetProperty("refunds")[0].GetProperty("providerBears").GetDecimal());
        Assert.Equal(20m, preview.GetProperty("refunds")[0].GetProperty("commissionReversed").GetDecimal());
        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);
        Assert.Equal("Refunded", body.GetProperty("finalBookingStatus").GetString());
        var refund = body.GetProperty("refunds")[0];
        Assert.Equal(200m, refund.GetProperty("amount").GetDecimal());
        Assert.Equal("ProviderReversal", refund.GetProperty("method").GetString());
        Assert.Equal("Requested", refund.GetProperty("status").GetString());
        var stored = await _factory.WithDbValueAsync(db => db.Set<Refund>().AsNoTracking()
            .SingleAsync(r => r.PublicId == refund.GetProperty("refundPublicId").GetGuid()));
        Assert.True(stored.RecoverFromProvider);
        Assert.NotNull(stored.CaseId);
        var followUp = body.GetProperty("followUpBooking").GetProperty("bookingPublicId").GetGuid();
        var rework = await _factory.WithDbValueAsync(db => db.Set<Booking>().AsNoTracking().SingleAsync(b => b.PublicId == followUp));
        var parent = await StoredAsync(bookingId);
        Assert.Equal(parent.Id, rework.ParentBookingId);
        Assert.Equal(BookingStatus.Requested, rework.Status);
        Assert.Equal(0m, rework.EstimatedTotal);
        Assert.Equal(parent.ProviderId, rework.ProviderId);
        Assert.False(parent.HasOpenDispute);

        // The refund can now be approved on the refund screen (the pause is lifted).
        var refunder = await TestAccounts.StaffAsync(_factory, "refunds.approve", "payments.view");
        var refundEtag = (await _client.Get(refunder, $"/api/v1/admin/refunds/{stored.PublicId}")).Headers.ETag!.Tag.Trim('"');
        var approved = await _client.SendAsync(refunder, HttpMethod.Post, $"/api/v1/admin/refunds/{stored.PublicId}/approve",
            new { reason = new { text = "Refund agreed in the dispute resolution." } }, idempotencyKey: true, ifMatch: refundEtag);
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        _ = worker;
    }

    [DatabaseFact]
    public async Task An_agent_recommends_and_escalates_but_cannot_resolve()
    {
        var (_, _, _, caseId) = await DisputedAtHandInAsync();
        var admin = await TestAccounts.StaffAsync(_factory, "disputes.view", "disputes.resolve", "cases.assign");
        var agent = await AgentAsync();
        await Assign(admin, caseId, agent.PublicId);

        var refundOnUnpaid = await _client.Post(agent, $"{Support}/{caseId}/recommend", new
        {
            outcomes = new[] { new { outcome = "FullRefund", faultParty = "Provider" } }, reasoning = "Customer wants money back.",
        });
        var recommended = await _client.Post(agent, $"{Support}/{caseId}/recommend", new
        {
            outcomes = new[] { new { outcome = "PriceReduction", amount = 100m, faultParty = "Provider" } },
            reasoning = "Photos show part of the work is missing.",
        });
        var badCode = await _client.Post(agent, $"{Support}/{caseId}/escalate",
            new { reason = new { code = "made-up", text = "Needs a decision from an admin." } });
        var escalated = await _client.Post(agent, $"{Support}/{caseId}/escalate",
            new { reason = new { code = "needs-refund-decision", text = "Needs a decision from an admin." } });
        var twice = await _client.Post(agent, $"{Support}/{caseId}/escalate",
            new { reason = new { code = "needs-refund-decision", text = "Needs a decision from an admin." } });
        var resolve = await _client.SendAsync(agent, HttpMethod.Post, $"{Admin}/{caseId}/resolve",
            new { outcomes = new[] { new { outcome = "NoAction" } }, reasonToParties = Reason }, idempotencyKey: true, ifMatch: "x");
        var tab = await Json(await _client.Get(admin, $"{Admin}?tab=escalated&pageSize=100"));
        var detail = await Json(await _client.Get(admin, $"{Admin}/{caseId}"));

        Assert.Equal("OUTCOME_NOT_APPLICABLE", await Code(refundOnUnpaid));
        Assert.Equal(HttpStatusCode.Created, recommended.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badCode.StatusCode);
        Assert.Equal(HttpStatusCode.OK, escalated.StatusCode);
        Assert.Equal("ALREADY_IN_STATE", await Code(twice));
        Assert.Equal(HttpStatusCode.Forbidden, resolve.StatusCode);
        Assert.Contains(caseId, Ids(tab));
        var recommendation = detail.GetProperty("recommendations")[0];
        Assert.Equal("PriceReduction", recommendation.GetProperty("outcomes")[0].GetProperty("outcome").GetString());
        Assert.Equal("Disputed", detail.GetProperty("bookingStatus").GetString()); // nothing changed on the booking
    }

    [DatabaseFact]
    public async Task Chat_is_read_through_a_dispute_with_an_audit_row_but_never_through_a_follow_up()
    {
        var (_, _, bookingId, caseId) = await DisputedAtHandInAsync();
        var admin = await TestAccounts.StaffAsync(_factory, "disputes.view", "disputes.resolve");
        var noChatAgent = await TestAccounts.CreateAsync(_factory, [RoleId.SupportAgent], staffPermissions: ["cases.assigned"],
            app: ClientApp.AdminWeb, activeRole: RoleId.SupportAgent, fullName: "Ravi Support");

        var chat = await _client.Get(admin, $"{Admin}/{caseId}/chat");
        var body = await Json(chat);
        var followUp = await FollowUpAsync(bookingId);
        var noChat = await _client.Get(admin, $"{Admin}/{followUp}/chat");
        var agentChat = await _client.Get(noChatAgent, $"{Support}/{caseId}/chat");

        Assert.Equal(HttpStatusCode.OK, chat.StatusCode);
        Assert.Equal("Your access to this chat is logged.", body.GetProperty("accessNotice").GetString());
        Assert.Equal(1, await AuditCountAsync("chat.access", caseId));
        Assert.Equal("CHAT_NOT_AVAILABLE", await Code(noChat));
        Assert.Equal(HttpStatusCode.Forbidden, agentChat.StatusCode);
    }

    [DatabaseFact]
    public async Task Work_unconfirmed_for_48_hours_gets_one_follow_up_case_that_admins_close()
    {
        var world = await WorldAsync();
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await SubmittedAsync(world, customer, worker, "10:00");
        var stored = await StoredAsync(bookingId);
        await _factory.WithDbAsync(async db =>
        {
            var booking = await db.Set<Booking>().SingleAsync(b => b.Id == stored.Id);
            booking.WorkSubmittedAt = _factory.Clock.UtcNow.UtcDateTime.AddHours(-49);
            await db.SaveChangesAsync();
        });
        var admin = await TestAccounts.StaffAsync(_factory, "disputes.view", "disputes.resolve");

        await RunFollowUpsAsync();
        await RunFollowUpsAsync();
        var cases = await _factory.WithDbValueAsync(db => db.Set<SupportCase>().AsNoTracking()
            .Where(c => c.BookingId == stored.Id && c.Type == CaseType.CompletionFollowUp).ToListAsync());
        var followUp = Assert.Single(cases).PublicId;
        var list = await Json(await _client.Get(admin, $"{Admin}?type=CompletionFollowUp&raisedBy=System&pageSize=100"));
        var resolveIt = await Preview(admin, followUp, new[] { new { outcome = "NoAction" } });
        var closed = await _client.SendAsync(admin, HttpMethod.Post, $"{Admin}/{followUp}/close",
            new { outcomeNote = "The customer confirmed the job on the phone." }, idempotencyKey: true,
            ifMatch: await ETagAsync(admin, followUp));

        Assert.Equal(CaseStatus.Open, cases[0].Status);
        Assert.Equal(customer.Account.UserId, cases[0].AgainstUserId);
        Assert.Contains(followUp, Ids(list));
        Assert.Equal("WRONG_CASE_TYPE", await Code(resolveIt));
        Assert.Equal("Resolved", (await Json(closed)).GetProperty("status").GetString());
    }

    [DatabaseFact]
    public async Task A_dispute_is_settled_with_resolve_not_close()
    {
        var (_, _, _, caseId) = await DisputedAtHandInAsync();
        var admin = await TestAccounts.StaffAsync(_factory, "disputes.view", "disputes.resolve");

        var closed = await _client.SendAsync(admin, HttpMethod.Post, $"{Admin}/{caseId}/close",
            new { outcomeNote = "Closing this without a decision." }, idempotencyKey: true, ifMatch: await ETagAsync(admin, caseId));

        Assert.Equal("WRONG_CASE_TYPE", await Code(closed));
    }

    // ---------- helpers ----------

    private async Task<BookingTestWorld> WorldAsync()
    {
        if (_world is null)
        {
            _world = await BookingTestWorld.CreateAsync(_factory);
            await _world.SetCommissionAsync(10);
        }

        return _world;
    }

    private Task<TestAccount> AgentAsync() =>
        TestAccounts.CreateAsync(_factory, [RoleId.SupportAgent],
            staffPermissions: ["cases.assigned", "bookings.view-limited", "chat.read-for-assigned-case"],
            app: ClientApp.AdminWeb, activeRole: RoleId.SupportAgent, fullName: "Mina Support");

    private async Task<(TestCustomer Customer, TestProvider Worker, string BookingId, Guid CaseId)> DisputedAtHandInAsync()
    {
        var world = await WorldAsync();
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await SubmittedAsync(world, customer, worker, "10:00");
        var reported = await _client.Post(customer.Account, Booking(bookingId) + "/report-problem",
            new { categoryCode = "work-not-completed", description = "The tap still leaks after the repair." });
        Assert.Equal(HttpStatusCode.OK, reported.StatusCode);
        var caseId = (await Json(reported)).GetProperty("case").GetProperty("publicId").GetGuid();
        return (customer, worker, bookingId, caseId);
    }

    private async Task<string> SubmittedAsync(BookingTestWorld world, TestCustomer customer, TestProvider worker,
        string localTime, string method = "Cash")
    {
        var request = JsonSerializer.SerializeToElement(world.Request(customer, worker, await world.TomorrowAsync(localTime)));
        var body = JsonSerializer.Deserialize<Dictionary<string, object?>>(request.GetRawText())!;
        body["paymentMethod"] = method;
        var bookingId = await _client.BookAsync(customer, body);
        Assert.Equal(HttpStatusCode.OK, (await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { })).StatusCode);
        await _client.Post(worker.Account, Booking(bookingId) + "/start-travel", new { });
        var code = (await Json(await _client.Get(customer.Account, Booking(bookingId) + "/otp/arrival"))).GetProperty("code").GetString();
        await _client.Post(worker.Account, Booking(bookingId) + "/verify-arrival", new { code });
        await _client.Post(worker.Account, Booking(bookingId) + "/start-work", new { });
        var submitted = await _client.Post(worker.Account, Booking(bookingId) + "/submit-work", new { notes = "Fixed the tap." });
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        return bookingId;
    }

    /// <summary>A completed job paid online through the test gateway; returns the amount paid.</summary>
    private async Task<(TestCustomer Customer, TestProvider Worker, string BookingId, decimal Paid)> PaidOnlineJobAsync()
    {
        var world = await WorldAsync();
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await SubmittedAsync(world, customer, worker, "11:00", "Online");
        var code = (await Json(await _client.Get(customer.Account, Booking(bookingId) + "/otp/completion")))
            .GetProperty("code").GetString();
        Assert.Equal(HttpStatusCode.OK, (await _client.Post(worker.Account, Booking(bookingId) + "/verify-completion",
            new { code })).StatusCode);
        var started = await Json(await _client.Post(customer.Account, "/api/v1/payments/initiate",
            new { bookingId, purpose = "BookingPayment", returnUrl = ReturnUrl }));
        Gateway.Finish(started.GetProperty("launch").GetProperty("url").GetString()!.Split('/')[^1], "pay");
        var paymentId = started.GetProperty("paymentPublicId").GetString()!;
        var verified = await Json(await _client.Post(customer.Account, $"/api/v1/payments/{paymentId}/verify",
            new { attemptId = started.GetProperty("attemptId").GetString() }));
        Assert.Equal("Paid", verified.GetProperty("status").GetString());
        var amount = await _factory.WithDbValueAsync(db => db.Set<Payment>().AsNoTracking()
            .Where(p => p.PublicId == Guid.Parse(paymentId)).Select(p => p.Amount).SingleAsync());
        return (customer, worker, bookingId, amount);
    }

    private async Task<Guid> FollowUpAsync(string bookingId)
    {
        var booking = await StoredAsync(bookingId);
        var id = Guid.CreateVersion7();
        await _factory.WithDbAsync(async db =>
        {
            var now = _factory.Clock.UtcNow.UtcDateTime;
            db.Set<SupportCase>().Add(new SupportCase
            {
                PublicId = id, CaseNumber = "CS-T" + Random.Shared.Next(100000, 999999), Type = CaseType.CompletionFollowUp,
                BookingId = booking.Id, RaisedByRole = ActorRoles.System, AgainstUserId = booking.CustomerUserId,
                Status = CaseStatus.Open, FirstResponseDueAt = now.AddHours(4), ResolutionDueAt = now.AddDays(2),
            });
            await db.SaveChangesAsync();
        });
        return id;
    }

    private async Task RunFollowUpsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<CaseFollowUps>().OpenDueAsync(CancellationToken.None);
    }

    private Task<HttpResponseMessage> Assign(TestAccount admin, Guid caseId, Guid agentId) =>
        _client.Post(admin, $"{Admin}/{caseId}/assign", new { agentId });

    private Task<HttpResponseMessage> Reject(TestAccount admin, Guid caseId, object body, string etag) =>
        _client.SendAsync(admin, HttpMethod.Post, $"{Admin}/{caseId}/reject", body, idempotencyKey: true, ifMatch: etag.Trim('"'));

    private Task<HttpResponseMessage> Preview(TestAccount admin, Guid caseId, object outcomes) =>
        _client.SendAsync(admin, HttpMethod.Post, $"{Admin}/{caseId}/resolve/preview",
            new { outcomes, reasonToParties = Reason });

    private Task<HttpResponseMessage> Resolve(TestAccount admin, Guid caseId, object outcomes, string etag) =>
        _client.SendAsync(admin, HttpMethod.Post, $"{Admin}/{caseId}/resolve",
            new { outcomes, reasonToParties = Reason }, idempotencyKey: true, ifMatch: etag);

    private async Task<string> ETagAsync(TestAccount admin, Guid caseId) =>
        (await _client.Get(admin, $"{Admin}/{caseId}")).Headers.ETag!.Tag.Trim('"');

    private static List<Guid> Ids(JsonElement list) =>
        list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("casePublicId").GetGuid()).ToList();

    private Task<int> AuditCountAsync(string action, Guid caseId) =>
        _factory.WithDbValueAsync(db => db.Set<AuditLog>().AsNoTracking()
            .CountAsync(a => a.Action == action && a.EntityId == caseId.ToString()));

    private Task<Booking> StoredAsync(string bookingId) =>
        _factory.WithDbValueAsync(db => db.Set<Booking>().AsNoTracking().SingleAsync(b => b.PublicId == Guid.Parse(bookingId)));

    private Task<string> NumberOfAsync(string bookingId) =>
        _factory.WithDbValueAsync(db => db.Set<Booking>().AsNoTracking()
            .Where(b => b.PublicId == Guid.Parse(bookingId)).Select(b => b.BookingNumber).SingleAsync());

    private async Task<List<(decimal Debit, decimal Credit, long? ProviderId)>> LinesAsync(long bookingId, string prefix) =>
        (await _factory.WithDbValueAsync(db => (from e in db.Set<LedgerEntry>().AsNoTracking()
                                                join a in db.Set<LedgerAccount>().AsNoTracking() on e.AccountId equals a.Id
                                                where e.BookingId == bookingId && e.Description.StartsWith(prefix)
                                                select new { e.Debit, e.Credit, a.ProviderId }).ToListAsync()))
        .Select(x => (x.Debit, x.Credit, x.ProviderId)).ToList();

    private async Task AssertBalancedAsync(long bookingId)
    {
        var journals = await _factory.WithDbValueAsync(db => db.Set<LedgerEntry>().AsNoTracking()
            .Where(e => e.BookingId == bookingId)
            .GroupBy(e => e.JournalId).Select(g => new { Debit = g.Sum(e => e.Debit), Credit = g.Sum(e => e.Credit) })
            .ToListAsync());
        Assert.NotEmpty(journals);
        Assert.All(journals, j => Assert.Equal(j.Debit, j.Credit));
    }
}
