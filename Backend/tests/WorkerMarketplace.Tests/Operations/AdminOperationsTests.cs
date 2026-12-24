using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Application.Operations.Settings;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Discovery;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Operations;

/// <summary>
/// Settings with history, service areas, reason lists, the dashboard, reports with CSV and product events
/// (§4, §13, §14, step 10.5). Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class AdminOperationsTests : IDisposable
{
    private const string Settings = "/api/v1/admin/settings";
    private const string Areas = "/api/v1/admin/areas";
    private const string Reasons = "/api/v1/admin/reason-codes";
    private const string Dashboard = "/api/v1/admin/dashboard";
    private const string Reports = "/api/v1/admin/reports";
    private static readonly object Reason = new { text = "Pilot feedback: providers need more time to respond." };

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public AdminOperationsTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ---------- settings ----------

    [DatabaseFact]
    public async Task A_setting_change_is_checked_audited_and_used_for_new_bookings_only()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var admin = await TestAccounts.StaffAsync(_factory, "settings.manage");
        var other = await TestAccounts.StaffAsync(_factory, "reports.view");

        var view = await Json(await _client.Get(admin, Settings));
        var booking = Group(view, "booking");
        var followUp = Item(booking, "completion.followup-hours");
        var etag = booking.GetProperty("etag").GetString()!;
        var before = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync("10:00")));

        var forbidden = await Put(other, "booking", [("booking.response-window.scheduled-minutes", "300")], etag);
        var outOfRange = await Put(admin, "booking", [("booking.response-window.scheduled-minutes", "5")], etag);
        var readOnly = await Put(admin, "booking", [("review.window-days", "10")], etag);
        var noReason = await _client.SendAsync(admin, HttpMethod.Put, Settings,
            new { group = "booking", changes = new[] { new { key = "completion.followup-hours", value = "24" } } },
            idempotencyKey: true, ifMatch: etag);
        var quotes = Group(view, "quotes").GetProperty("etag").GetString()!;
        var badQuote = await Put(admin, "quotes", [("quote.validity-default-days", "20"), ("quote.validity-max-days", "10")], quotes);
        var saved = await Put(admin, "booking", [("booking.response-window.scheduled-minutes", "300"), ("completion.followup-hours", "24")], etag);
        var savedBody = await Json(saved);
        var stale = await Put(admin, "booking", [("completion.followup-hours", "36")], etag);
        var after = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync("14:00")));

        Assert.Equal("48", followUp.GetProperty("value").GetString());
        Assert.Equal(12, followUp.GetProperty("min").GetInt32());
        Assert.Contains(view.GetProperty("readOnly").EnumerateArray(), r => r.GetProperty("key").GetString() == "review.window-days");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal("SETTING_OUT_OF_RANGE", await Code(outOfRange));
        Assert.Equal("READ_ONLY", await FieldCode(readOnly, "changes[0].key"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, noReason.StatusCode);
        Assert.Equal("SETTING_OUT_OF_RANGE", await Code(badQuote));
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal("new items only", savedBody.GetProperty("appliesTo").GetString());
        Assert.Equal("300", Item(savedBody.GetProperty("group"), "booking.response-window.scheduled-minutes").GetProperty("value").GetString());
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);

        // The booking made before keeps its 240-minute answer window; the new one gets 300.
        var now = _factory.Clock.UtcNow.UtcDateTime;
        var dues = await _factory.WithDbValueAsync(db => db.Set<Booking>().AsNoTracking()
            .Where(b => b.PublicId == Guid.Parse(before) || b.PublicId == Guid.Parse(after))
            .ToDictionaryAsync(b => b.PublicId.ToString(), b => b.ResponseDueAt!.Value));
        Assert.InRange((dues[before] - now).TotalMinutes, 239.9, 240.1);
        Assert.InRange((dues[after] - now).TotalMinutes, 299.9, 300.1);

        // Code that reads the options sees the saved values (the follow-up wait moved from a constant).
        using (var scope = _factory.Services.CreateScope())
        {
            Assert.Equal(24, scope.ServiceProvider.GetRequiredService<IOptions<RuleOptions>>().Value.CompletionFollowUpHours);
            Assert.Equal(300, scope.ServiceProvider.GetRequiredService<IOptions<DiscoveryOptions>>().Value.ScheduledResponseMinutes);
        }

        var audit = await _factory.WithDbValueAsync(db => db.Set<AuditLog>().AsNoTracking()
            .SingleAsync(a => a.Action == "settings.change" && a.ActorUserId == admin.UserId));
        Assert.Contains("\"completion.followup-hours\":\"48\"", audit.BeforeJson!, StringComparison.Ordinal);
        Assert.Contains("\"completion.followup-hours\":\"24\"", audit.AfterJson!, StringComparison.Ordinal);
        Assert.Equal(Reason.GetType().GetProperty("text")!.GetValue(Reason), audit.Note);
    }

    // ---------- areas ----------

    [DatabaseFact]
    public async Task Disabling_a_ward_stops_new_bookings_there_but_lets_existing_ones_continue()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var admin = await TestAccounts.StaffAsync(_factory, "settings.manage");
        var slot = await world.TomorrowAsync("10:00");
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, slot));
        var ward = world.Data.EnabledWard;
        var municipalityId = await _factory.WithDbValueAsync(db => db.Set<Ward>().Where(w => w.Id == ward).Select(w => w.MunicipalityId).SingleAsync());
        var search = $"/api/v1/providers/search?serviceId={world.Data.FixedService}&wardId={ward}"
                     + $"&slotStartUtc={SearchTestWorld.Iso(slot.Start)}&slotEndUtc={SearchTestWorld.Iso(slot.End)}";

        var wards = await Json(await _client.Get(admin, $"{Areas}?parentType=Municipality&parentId={municipalityId}"));
        var both = await _client.Post(admin, $"{Areas}/disable", new { wardIds = new[] { ward }, municipalityId, reason = Reason });
        var noReason = await _client.Post(admin, $"{Areas}/disable", new { wardIds = new[] { ward } });
        var unknown = await _client.Post(admin, $"{Areas}/disable", new { wardIds = new[] { 987654 }, reason = Reason });
        var disabled = await _client.Post(admin, $"{Areas}/disable", new { wardIds = new[] { ward }, reason = Reason });
        var disabledBody = await Json(disabled);
        var searchWhileOff = await _client.GetAsync(search);
        var accepted = await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        var enabled = await _client.Post(admin, $"{Areas}/enable", new { wardIds = new[] { ward }, reason = new { text = "Road reopened." } });
        var searchAgain = await _client.GetAsync(search);

        var row = wards.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetInt32() == ward);
        Assert.True(row.GetProperty("isEnabled").GetBoolean());
        Assert.Equal(1, row.GetProperty("openBookings").GetInt32());
        Assert.True(row.GetProperty("approvedProvidersCovering").GetInt32() >= 1);
        Assert.Equal("CHOOSE_ONE", await FieldCode(both, "wardIds"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, noReason.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(1, disabledBody.GetProperty("disabled").GetInt32());
        Assert.Equal(1, disabledBody.GetProperty("activeBookingsContinuing").GetInt32());
        Assert.Equal($"wardId={ward}&active=true", disabledBody.GetProperty("bookingsDrillDown").GetProperty("query").GetString());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, searchWhileOff.StatusCode);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(1, (await Json(enabled)).GetProperty("enabled").GetInt32());
        Assert.Equal(HttpStatusCode.OK, searchAgain.StatusCode);
        Assert.True(await _factory.WithDbValueAsync(db => db.Set<Notification>()
            .AnyAsync(n => n.UserId == customer.Account.UserId && n.Type == "area.disabled")));
        Assert.Equal(2, await _factory.WithDbValueAsync(db => db.Set<AuditLog>()
            .CountAsync(a => (a.Action == "area.disable" || a.Action == "area.enable") && a.ActorUserId == admin.UserId)));
    }

    // ---------- reason codes ----------

    [DatabaseFact]
    public async Task Reasons_can_be_added_relabelled_in_both_languages_and_retired_but_never_recoded()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "settings.manage");
        var list = await Json(await _client.Get(admin, $"{Reasons}?listCode=admin-cancel"));
        var unknownList = await _client.Get(admin, $"{Reasons}?listCode=nope");
        var noNepali = await _client.Post(admin, Reasons, new { listCode = "review-hide", code = "duplicate-review", labelEn = "Duplicate review" });
        var notAllowed = await _client.Post(admin, Reasons, new
        {
            listCode = "review-hide", code = "duplicate-review", labelEn = "Duplicate review", labelNe = "दोहोरिएको समीक्षा",
            isCustomerCaused = true,
        });
        var created = await _client.Post(admin, Reasons, new
        {
            listCode = "review-hide", code = "duplicate-review", labelEn = "Duplicate review", labelNe = "दोहोरिएको समीक्षा",
        });
        var duplicate = await _client.Post(admin, Reasons, new
        {
            listCode = "review-hide", code = "duplicate-review", labelEn = "Again", labelNe = "फेरि",
        });
        var etag = created.Headers.ETag!.Tag.Trim('"');
        var url = $"{Reasons}/review-hide/duplicate-review";
        var updated = await _client.SendAsync(admin, HttpMethod.Put, url,
            new { labelNe = "एउटै समीक्षा दोहोरिएको", isActive = false }, idempotencyKey: true, ifMatch: etag);
        var stale = await _client.SendAsync(admin, HttpMethod.Put, url, new { sortOrder = 1 }, idempotencyKey: true, ifMatch: etag);
        var active = await Json(await _client.Get(admin, $"{Reasons}?listCode=review-hide"));
        var all = await Json(await _client.Get(admin, $"{Reasons}?listCode=review-hide&includeInactive=true"));

        Assert.All(list.GetProperty("items").EnumerateArray(), i => Assert.Equal("admin-cancel", i.GetProperty("listCode").GetString()));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknownList.StatusCode);
        Assert.Equal("REQUIRED", await FieldCode(noNepali, "labelNe"));
        Assert.Equal("NOT_ALLOWED", await FieldCode(notAllowed, "isCustomerCaused"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("DUPLICATE_CODE", await Code(duplicate));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal("एउटै समीक्षा दोहोरिएको", (await Json(updated)).GetProperty("labelNe").GetString());
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.DoesNotContain(active.GetProperty("items").EnumerateArray(), i => i.GetProperty("code").GetString() == "duplicate-review");
        Assert.Contains(all.GetProperty("items").EnumerateArray(), i => i.GetProperty("code").GetString() == "duplicate-review");
        Assert.Equal(2, await _factory.WithDbValueAsync(db => db.Set<AuditLog>()
            .CountAsync(a => a.Action.StartsWith("reason-code.") && a.EntityId == "review-hide/duplicate-review")));
    }

    // ---------- dashboard ----------

    [DatabaseFact]
    public async Task The_dashboard_counts_what_needs_action_and_hides_cards_the_caller_cannot_open()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var full = await TestAccounts.StaffAsync(_factory, "dashboard.view", "kyc.review", "cases.assign", "bookings.view",
            "payments.view", "fraud.manage", "users.view");
        var narrow = await TestAccounts.StaffAsync(_factory, "dashboard.view", "bookings.view");
        var none = await TestAccounts.StaffAsync(_factory, "reports.view");

        var before = await Json(await _client.Get(full, Dashboard));
        await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync("10:00")));
        var after = await Json(await _client.Get(full, Dashboard));
        var limited = await Json(await _client.Get(narrow, Dashboard));
        var forbidden = await _client.Get(none, Dashboard);
        var today = world.Providers.NepalToday();
        var tooLong = await _client.Get(full, $"{Dashboard}?from={today.AddDays(-400):yyyy-MM-dd}&to={today:yyyy-MM-dd}");
        var future = await _client.Get(full, $"{Dashboard}?from={today:yyyy-MM-dd}&to={today.AddDays(1):yyyy-MM-dd}");

        string[] cards = ["pendingKyc", "openCases", "unassignedCases", "completionFollowUps", "companyJobsUnassigned",
            "paymentExceptions", "payoutsDue", "openFraudFlags"];
        Assert.Equal(cards, after.GetProperty("needsAction").EnumerateArray().Select(c => c.GetProperty("key").GetString()));
        Assert.Equal(["companyJobsUnassigned"], limited.GetProperty("needsAction").EnumerateArray().Select(c => c.GetProperty("key").GetString()));
        Assert.False(limited.GetProperty("kpis").TryGetProperty("newUsers", out _));
        Assert.Equal(Kpi(before, "activeBookings") + 1, Kpi(after, "activeBookings"));
        Assert.True(Kpi(after, "newUsers") >= Kpi(before, "newUsers"));
        Assert.Contains(after.GetProperty("activeByStatus").EnumerateArray(), s => s.GetProperty("status").GetString() == "Requested");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal("DATE_RANGE_INVALID", await FieldCode(tooLong, "to"));
        Assert.Equal("DATE_RANGE_INVALID", await FieldCode(future, "to"));
    }

    /// <summary>
    /// Phase 10 exit check (D-114): the dashboard and the reports agree with the records. Every dashboard card and count
    /// that opens a list equals that list's total; the reports equal the dashboard for the same days, and commission
    /// equals the ledger's commission account.
    /// </summary>
    [DatabaseFact]
    public async Task Dashboard_and_report_totals_equal_the_lists_and_the_ledger()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync("10:00")));
        var admin = await TestAccounts.StaffAsync(_factory, "dashboard.view", "kyc.review", "cases.assign", "disputes.view",
            "bookings.view", "payments.view", "fraud.manage", "users.view", "reports.view");
        var today = world.Providers.NepalToday();
        var range = $"from={today.AddDays(-29):yyyy-MM-dd}&to={today:yyyy-MM-dd}";
        var dashboard = await Json(await _client.Get(admin, $"{Dashboard}?{range}"));

        var checkedLists = 0;
        foreach (var card in dashboard.GetProperty("needsAction").EnumerateArray())
        {
            var drill = card.GetProperty("drillDown");
            var list = await _client.Get(admin, $"/api/v1/admin/{drill.GetProperty("resource").GetString()}?{drill.GetProperty("query").GetString()}&pageSize=1");
            Assert.True(list.StatusCode == HttpStatusCode.OK, $"{card.GetProperty("key").GetString()}: {list.StatusCode}");
            Assert.True(card.GetProperty("count").GetInt32() == (await Json(list)).GetProperty("totalCount").GetInt32(),
                $"card {card.GetProperty("key").GetString()} differs from its list");
            checkedLists++;
        }

        // People lists are searched by POST (phone numbers never go in an address); the count's filter is the same.
        var users = await Json(await _client.Post(admin, "/api/v1/admin/users/search", new
        {
            filters = new { joinedFrom = today.AddDays(-29).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), joinedTo = today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) },
            pageSize = 1,
        }));
        Assert.Equal(Kpi(dashboard, "newUsers"), users.GetProperty("totalCount").GetInt32());
        checkedLists++;

        foreach (var key in new[] { "completedBookings", "cancellations" })
        {
            var figure = dashboard.GetProperty("kpis").GetProperty(key);
            var drill = figure.GetProperty("drillDown");
            var response = await _client.Get(admin,
                $"/api/v1/admin/{drill.GetProperty("resource").GetString()}?{drill.GetProperty("query").GetString()}&pageSize=1");
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{key}: {response.StatusCode} {await response.Content.ReadAsStringAsync()}");
            var list = await Json(response);
            Assert.True(figure.GetProperty("value").GetDecimal() == list.GetProperty("totalCount").GetInt32(), $"count {key} differs from its list");
            checkedLists++;
        }

        var active = await Json(await _client.Get(admin, "/api/v1/admin/bookings?active=true&pageSize=1"));
        Assert.Equal(Kpi(dashboard, "activeBookings"), active.GetProperty("totalCount").GetInt32());
        Assert.Equal(Kpi(dashboard, "activeBookings"),
            dashboard.GetProperty("activeByStatus").EnumerateArray().Sum(s => s.GetProperty("count").GetInt32()));

        var bookings = await Json(await _client.Get(admin, $"{Reports}/bookings?{range}"));
        var cashOnline = await Json(await _client.Get(admin, $"{Reports}/cash-vs-online?{range}"));
        var revenue = await Json(await _client.Get(admin, $"{Reports}/revenue-commission?{range}"));
        Assert.Equal(Kpi(dashboard, "completedBookings"), Sum(bookings, "completed"));
        Assert.Equal(Kpi(dashboard, "gmv"), Sum(bookings, "completedAmount"));
        Assert.Equal(Kpi(dashboard, "cancellations"), Sum(bookings, "cancelled"));
        Assert.Equal(Sum(bookings, "completed"), Sum(cashOnline, "cashBookings") + Sum(cashOnline, "onlineBookings"));
        Assert.Equal(Sum(bookings, "completedAmount"), Sum(cashOnline, "cashAmount") + Sum(cashOnline, "onlineAmount"));
        var start = today.AddDays(-29).ToDateTime(TimeOnly.MinValue).AddMinutes(-345); // Nepal midnight in UTC (UTC+5:45)
        var end = today.AddDays(1).ToDateTime(TimeOnly.MinValue).AddMinutes(-345);
        var ledgerCommission = await _factory.WithDbValueAsync(db =>
            (from e in db.Set<LedgerEntry>().AsNoTracking()
             join a in db.Set<LedgerAccount>().AsNoTracking() on e.AccountId equals a.Id
             where a.AccountType == LedgerAccountType.PlatformCommission && e.PostedAt >= start && e.PostedAt < end
             select (decimal?)(e.Credit - e.Debit)).SumAsync());
        Assert.Equal(ledgerCommission ?? 0, Sum(revenue, "commissionEarned"));
        Assert.Equal(11, checkedLists);
    }

    // ---------- reports and product events ----------

    [DatabaseFact]
    public async Task Reports_total_the_range_export_as_audited_csv_and_count_product_events_without_personal_data()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var admin = await TestAccounts.StaffAsync(_factory, "reports.view");
        var other = await TestAccounts.StaffAsync(_factory, "dashboard.view");
        var today = world.Providers.NepalToday();
        var range = $"from={today.AddDays(-6):yyyy-MM-dd}&to={today:yyyy-MM-dd}";
        var slot = await world.TomorrowAsync("10:00");
        var pilotBefore = await Json(await _client.Get(admin, $"{Reports}/pilot-metrics?{range}"));
        var bookingsBefore = await Json(await _client.Get(admin, $"{Reports}/bookings?{range}"));

        var anonymous = Guid.NewGuid();
        var search = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/providers/search?serviceId={world.Data.FixedService}&wardId={world.Data.EnabledWard}"
            + $"&slotStartUtc={SearchTestWorld.Iso(slot.Start)}&slotEndUtc={SearchTestWorld.Iso(slot.End)}");
        search.Headers.Add("X-Anonymous-Id", anonymous.ToString());
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(search)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/api/v1/providers/{worker.Provider.PublicId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.Post(customer.Account, Preview, world.Preview(customer, worker, slot))).StatusCode);
        await _client.BookAsync(customer, world.Request(customer, worker, slot));

        var pilot = await Json(await _client.Get(admin, $"{Reports}/pilot-metrics?{range}"));
        var bookings = await Json(await _client.Get(admin, $"{Reports}/bookings?{range}&wardId={world.Data.EnabledWard}"));
        var bookingsAll = await Json(await _client.Get(admin, $"{Reports}/bookings?{range}"));
        var categoryPublicId = await _factory.WithDbValueAsync(db => db.Set<ServiceCategory>().AsNoTracking()
            .Where(c => db.Set<Service>().Any(v => v.PublicId == world.Data.FixedService && v.CategoryId == c.Id))
            .Select(c => c.PublicId).SingleAsync());
        var byCategory = await Json(await _client.Get(admin, $"{Reports}/bookings?{range}&wardId={world.Data.EnabledWard}&categoryId={categoryPublicId}"));
        var unknownCategory = await _client.Get(admin, $"{Reports}/bookings?{range}&categoryId={Guid.NewGuid()}");
        var csv = await _client.Get(admin, $"{Reports}/cash-vs-online?{range}&format=csv");
        var csvText = await csv.Content.ReadAsStringAsync();
        var unknown = await _client.Get(admin, $"{Reports}/everything?{range}");
        var noRange = await _client.Get(admin, $"{Reports}/bookings");
        var badFormat = await _client.Get(admin, $"{Reports}/bookings?{range}&format=xml");
        var forbidden = await _client.Get(other, $"{Reports}/bookings?{range}");
        foreach (var report in new[] { "revenue-commission", "refunds", "payouts-settlements", "provider-performance" })
        {
            Assert.Equal(HttpStatusCode.OK, (await _client.Get(admin, $"{Reports}/{report}?{range}")).StatusCode);
        }

        Assert.Equal(Sum(pilotBefore, "searches") + 1, Sum(pilot, "searches"));
        Assert.Equal(Sum(pilotBefore, "providerViews") + 1, Sum(pilot, "providerViews"));
        Assert.Equal(Sum(pilotBefore, "bookingsStarted") + 1, Sum(pilot, "bookingsStarted"));
        Assert.Equal(Sum(pilotBefore, "bookingsSubmitted") + 1, Sum(pilot, "bookingsSubmitted"));
        Assert.Equal(7, pilot.GetProperty("rows").GetArrayLength());
        Assert.Equal(1m, Sum(bookings, "created"));
        Assert.Equal(Sum(bookingsBefore, "created") + 1, Sum(bookingsAll, "created"));
        Assert.Equal(1m, Sum(byCategory, "created"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknownCategory.StatusCode);
        Assert.Equal("text/csv; charset=utf-8", csv.Content.Headers.ContentType!.ToString());
        Assert.Equal($"cash-vs-online_{today.AddDays(-6):yyyy-MM-dd}_{today:yyyy-MM-dd}.csv", csv.Content.Headers.ContentDisposition!.FileName);
        Assert.StartsWith("date,cashBookings,cashAmount,onlineBookings,onlineAmount", csvText.TrimStart('\uFEFF'), StringComparison.Ordinal);
        Assert.Equal(8, csvText.Trim().Split('\n').Length);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("DATE_RANGE_INVALID", await FieldCode(noRange, "from"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badFormat.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(1, await _factory.WithDbValueAsync(db => db.Set<AuditLog>()
            .CountAsync(a => a.Action == "report.export" && a.ActorUserId == admin.UserId)));

        // Events carry ids and counts only; a logged-out search is linked by the app-made id, never to a person.
        var events = await _factory.WithDbValueAsync(db => db.Set<ProductEvent>().AsNoTracking()
            .Where(e => e.AnonymousId == anonymous || e.UserId == customer.Account.UserId).ToListAsync());
        var logged = events.Single(e => e.EventType == "search");
        Assert.Null(logged.UserId);
        Assert.Contains("\"results\":", logged.PropsJson!, StringComparison.Ordinal);
        Assert.All(events, e => Assert.DoesNotContain("Sita", e.PropsJson ?? "", StringComparison.Ordinal));
        Assert.Contains(events, e => e.EventType == "booking-submitted" && e.UserId == customer.Account.UserId);
    }

    // ---------- helpers ----------

    private Task<HttpResponseMessage> Put(TestAccount admin, string group, (string Key, string Value)[] changes, string etag) =>
        _client.SendAsync(admin, HttpMethod.Put, Settings,
            new { group, changes = changes.Select(c => new { key = c.Key, value = c.Value }).ToArray(), reason = Reason },
            idempotencyKey: true, ifMatch: etag.Trim('"'));

    private static JsonElement Group(JsonElement view, string name) =>
        view.GetProperty("groups").EnumerateArray().Single(g => g.GetProperty("group").GetString() == name);

    private static JsonElement Item(JsonElement group, string key) =>
        group.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("key").GetString() == key);

    private static decimal Kpi(JsonElement view, string key) => view.GetProperty("kpis").GetProperty(key).GetProperty("value").GetDecimal();

    private static decimal Sum(JsonElement report, string key) => report.GetProperty("summary").GetProperty(key).GetDecimal();
}
