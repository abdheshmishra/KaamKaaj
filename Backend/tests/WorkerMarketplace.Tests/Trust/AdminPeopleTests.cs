using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Trust;

/// <summary>
/// Admin user and provider pages (§7, step 10.2): search, detail, showing a phone once, restrict, suspend (with the
/// safety cancel), reactivate, and suspending a whole provider. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class AdminPeopleTests : IDisposable
{
    private const string Users = "/api/v1/admin/users";
    private const string Providers = "/api/v1/admin/providers";
    private static readonly object Cash = new { code = "cash-mismatch-pattern", text = "Three unresolved cash mismatches in November." };
    private static readonly object Safety = new { code = "safety-concern", text = "Threatening behaviour reported during a job." };
    private static readonly object Lift = new { text = "Reviewed again and resolved in the person's favour." };

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public AdminPeopleTests()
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
    public async Task Search_finds_a_customer_by_phone_in_any_format_and_never_lists_staff()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync("Sita Sharma");
        var phone = await PhoneOfAsync(customer.Account.UserId);
        var admin = await TestAccounts.StaffAsync(_factory, "users.view");
        var local = phone[4..9] + "-" + phone[9..]; // "98123-45678" for "+9779812345678"

        var byPhone = await Json(await Search(admin, new { q = local }));
        var byName = await Json(await Search(admin, new { q = "Test Admin" }));
        var tooShort = await Search(admin, new { q = "S" });

        var item = Assert.Single(byPhone.GetProperty("items").EnumerateArray());
        Assert.Equal(customer.Account.PublicId, item.GetProperty("userPublicId").GetGuid());
        Assert.Equal($"{phone[4..6]}XX-XXX-{phone[^3..]}", item.GetProperty("phoneMasked").GetString());
        Assert.Contains("Customer", Strings(item.GetProperty("roles")));
        Assert.Equal(0, byName.GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooShort.StatusCode);
    }

    [DatabaseFact]
    public async Task Detail_hides_payments_without_payments_view_and_is_audited()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var viewer = await TestAccounts.StaffAsync(_factory, "users.view");
        var money = await TestAccounts.StaffAsync(_factory, "users.view", "payments.view", "users.restrict");

        var plain = await Json(await _client.Get(viewer, $"{Users}/{customer.Account.PublicId}?include=cases,payments"));
        var full = await Json(await _client.Get(money, $"{Users}/{customer.Account.PublicId}?include=cases,payments"));
        var badInclude = await _client.Get(viewer, $"{Users}/{customer.Account.PublicId}?include=chat");
        var unknown = await _client.Get(viewer, $"{Users}/{Guid.NewGuid()}");

        Assert.Equal(JsonValueKind.Null, plain.GetProperty("payments").ValueKind);
        Assert.Equal(JsonValueKind.Array, plain.GetProperty("cases").ValueKind);
        Assert.DoesNotContain("restrict", Strings(plain.GetProperty("allowedActions")));
        Assert.Equal(0m, full.GetProperty("payments").GetProperty("unpaidCancellationFees").GetDecimal());
        Assert.Contains("restrict", Strings(full.GetProperty("allowedActions")));
        Assert.Contains("revealPhone", Strings(full.GetProperty("allowedActions")));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badInclude.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(2, await AuditCountAsync("user.view", customer.Account.PublicId));
    }

    [DatabaseFact]
    public async Task Reveal_phone_returns_the_number_once_and_the_audit_never_holds_it()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var phone = await PhoneOfAsync(customer.Account.UserId);
        var admin = await TestAccounts.StaffAsync(_factory, "users.view");

        var revealed = await _client.SendAsync(admin, HttpMethod.Post, $"{Users}/{customer.Account.PublicId}/reveal-phone",
            new { reason = new { text = "Calling about failed refund transfer CS-1042." } });
        var noReason = await _client.SendAsync(admin, HttpMethod.Post,
            $"{Users}/{customer.Account.PublicId}/reveal-phone", new { });

        Assert.Equal(HttpStatusCode.OK, revealed.StatusCode);
        Assert.Equal("no-store", revealed.Headers.CacheControl?.ToString());
        Assert.Equal(phone, (await Json(revealed)).GetProperty("phoneNumber").GetString());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, noReason.StatusCode);
        var row = await _factory.WithDbValueAsync(db => db.Set<AuditLog>().AsNoTracking()
            .SingleAsync(a => a.Action == "user.reveal-phone" && a.EntityId == customer.Account.PublicId.ToString()));
        Assert.DoesNotContain(phone[4..], (row.AfterJson ?? "") + row.Note, StringComparison.Ordinal);
    }

    [DatabaseFact]
    public async Task A_restricted_customer_cannot_book_until_reactivated_and_is_told_why()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var admin = await TestAccounts.StaffAsync(_factory, "users.view", "users.restrict");
        var etag = await ETagAsync(admin, customer.Account.PublicId);

        var noReason = await Act(admin, customer.Account.PublicId, "restrict", new { tellUser = true }, etag);
        var stale = await Act(admin, customer.Account.PublicId, "restrict", new { reason = Cash }, "AAAAAAAAAAA=");
        var restricted = await Act(admin, customer.Account.PublicId, "restrict", new { reason = Cash, tellUser = true }, etag);
        var booking = await _client.Post(customer.Account, BookingsUrl, world.Request(customer, worker, await world.TomorrowAsync()));
        var meRestricted = await Json(await _client.Get(customer.Account, "/api/v1/auth/me"));
        var again = await Act(admin, customer.Account.PublicId, "restrict", new { reason = Cash },
            await ETagAsync(admin, customer.Account.PublicId));
        var reactivated = await Act(admin, customer.Account.PublicId, "reactivate", new { reason = Lift },
            await ETagAsync(admin, customer.Account.PublicId));
        var bookedLater = await _client.Post(customer.Account, BookingsUrl,
            world.Request(customer, worker, await world.TomorrowAsync("13:00")));
        var reactivateActive = await Act(admin, customer.Account.PublicId, "reactivate", new { reason = Lift },
            await ETagAsync(admin, customer.Account.PublicId));
        var meActive = await Json(await _client.Get(customer.Account, "/api/v1/auth/me"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, noReason.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.OK, restricted.StatusCode);
        Assert.Equal("Restricted", (await Json(restricted)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, booking.StatusCode);
        Assert.Equal("ACCOUNT_RESTRICTED", await Code(booking));
        // A-06: the person sees the reason list's label (never the admin's note) and since when; nothing once lifted.
        Assert.Equal("Restricted", meRestricted.GetProperty("status").GetString());
        var shown = meRestricted.GetProperty("restriction");
        var label = await _factory.WithDbValueAsync(db => db.Set<ReasonCode>().AsNoTracking()
            .Where(r => r.ListCode == ReasonLists.RestrictionReason && r.Code == "cash-mismatch-pattern").Select(r => r.LabelEn).SingleAsync());
        Assert.Equal(label, shown.GetProperty("reason").GetString());
        Assert.DoesNotContain("Three unresolved cash mismatches", shown.GetRawText(), StringComparison.Ordinal);
        Assert.True(shown.GetProperty("since").GetDateTime() <= DateTime.UtcNow.AddMinutes(1));
        Assert.Equal(JsonValueKind.Null, shown.GetProperty("endsAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, meActive.GetProperty("restriction").ValueKind);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(HttpStatusCode.OK, reactivated.StatusCode);
        Assert.Equal(HttpStatusCode.Created, bookedLater.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, reactivateActive.StatusCode);
        var rows = await _factory.WithDbValueAsync(db => db.Set<AccountRestriction>().AsNoTracking()
            .Where(r => r.UserId == customer.Account.UserId).ToListAsync());
        var row = Assert.Single(rows);
        Assert.NotNull(row.LiftedAt);
        var notices = await _factory.WithDbValueAsync(db => db.Set<Notification>().AsNoTracking()
            .Where(n => n.UserId == customer.Account.UserId && n.Type.StartsWith("account.")).Select(n => n.Type).ToListAsync());
        Assert.Contains("account.restricted", notices);
        Assert.Contains("account.reactivated", notices);
        Assert.Equal(1, await AuditCountAsync("user.restrict", customer.Account.PublicId));
        Assert.Equal(1, await AuditCountAsync("user.reactivate", customer.Account.PublicId));
    }

    [DatabaseFact]
    public async Task Staff_cannot_restrict_their_own_customer_account()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var admin = await TestAccounts.StaffAsync(_factory, "users.view", "users.restrict");
        var phone = await PhoneOfAsync(customer.Account.UserId);
        await _factory.WithDbAsync(async db =>
        {
            var staff = await db.Set<User>().SingleAsync(u => u.Id == admin.UserId);
            staff.PhoneNumber = phone; // a staff member may also have a customer account with the same phone (T-18)
            await db.SaveChangesAsync();
        });

        var response = await Act(admin, customer.Account.PublicId, "restrict", new { reason = Cash },
            await ETagAsync(admin, customer.Account.PublicId));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("SELF_ACTION_NOT_ALLOWED", await Code(response));
    }

    [DatabaseFact]
    public async Task A_safety_suspension_must_cancel_active_bookings_without_a_fee_and_needs_bookings_cancel()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        Assert.Equal(HttpStatusCode.OK, (await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { })).StatusCode);
        var restrictOnly = await TestAccounts.StaffAsync(_factory, "users.view", "users.restrict");
        var admin = await TestAccounts.StaffAsync(_factory, "users.view", "users.restrict", "bookings.cancel");

        var noCancel = await Act(admin, customer.Account.PublicId, "suspend",
            new { reason = Safety, cancelActiveBookings = false }, await ETagAsync(admin, customer.Account.PublicId));
        var noPermission = await Act(restrictOnly, customer.Account.PublicId, "suspend",
            new { reason = Safety, cancelActiveBookings = true }, await ETagAsync(admin, customer.Account.PublicId));
        var suspended = await Act(admin, customer.Account.PublicId, "suspend",
            new { reason = Safety, tellUser = false, cancelActiveBookings = true }, await ETagAsync(admin, customer.Account.PublicId));
        var body = await Json(suspended);
        var afterwards = await _client.Get(customer.Account, Booking(bookingId));

        Assert.Equal("SAFETY_CANCEL_REQUIRED", await Code(noCancel));
        Assert.Equal(HttpStatusCode.Forbidden, noPermission.StatusCode);
        Assert.Equal(HttpStatusCode.OK, suspended.StatusCode);
        Assert.Equal("Suspended", body.GetProperty("status").GetString());
        var cancelled = Assert.Single(body.GetProperty("cancelledBookings").EnumerateArray());
        Assert.Equal("Cancelled", cancelled.GetProperty("status").GetString());
        Assert.Equal(0, body.GetProperty("continuingBookings").GetInt32());
        Assert.Equal(HttpStatusCode.Forbidden, afterwards.StatusCode);
        Assert.Equal("ACCOUNT_SUSPENDED", await Code(afterwards));
        Assert.Equal(0, await _factory.WithDbValueAsync(db => db.Set<UserSession>().AsNoTracking()
            .CountAsync(x => x.UserId == customer.Account.UserId && x.RevokedAt == null))); // sessions ended
        var stored = await _factory.WithDbValueAsync(db => db.Set<Booking>().AsNoTracking()
            .SingleAsync(b => b.PublicId == Guid.Parse(bookingId)));
        Assert.Equal(BookingStatus.Cancelled, stored.Status);
        Assert.Equal("Admin", stored.CancelledByRole);
        Assert.Null(stored.CancellationFee);
        Assert.False(stored.CancelCustomerCaused);
        Assert.Equal(1, await AuditCountAsync("booking.cancel", Guid.Parse(bookingId)));
        Assert.Equal(1, await AuditCountAsync("user.suspend", customer.Account.PublicId));
    }

    [DatabaseFact]
    public async Task A_suspended_provider_leaves_search_but_finishes_existing_jobs_until_reactivated()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        var admin = await TestAccounts.StaffAsync(_factory, "users.view", "users.restrict");
        var providerId = worker.Provider.PublicId;
        var etag = (await _client.Get(admin, $"{Providers}/{providerId}")).Headers.ETag!.Tag.Trim('"');

        var safetyWithout = await ProviderAct(admin, providerId, "suspend",
            new { reason = Safety, cancelActiveBookings = false }, etag);
        var suspended = await ProviderAct(admin, providerId, "suspend",
            new { reason = new { code = "policy-breach", text = "Registration expired; renewal not provided." } }, etag);
        var body = await Json(suspended);
        var publicPage = await _client.GetAsync($"/api/v1/providers/{providerId}");
        var newBooking = await _client.Post(customer.Account, BookingsUrl,
            world.Request(customer, worker, await world.TomorrowAsync("14:00")));
        var travel = await _client.Post(worker.Account, Booking(bookingId) + "/start-travel", new { });
        var etag2 = (await _client.Get(admin, $"{Providers}/{providerId}")).Headers.ETag!.Tag.Trim('"');
        var reactivated = await ProviderAct(admin, providerId, "reactivate", new { reason = Lift }, etag2);
        var etag3 = (await _client.Get(admin, $"{Providers}/{providerId}")).Headers.ETag!.Tag.Trim('"');
        var twice = await ProviderAct(admin, providerId, "reactivate", new { reason = Lift }, etag3);

        Assert.Equal("SAFETY_CANCEL_REQUIRED", await Code(safetyWithout));
        Assert.Equal(HttpStatusCode.OK, suspended.StatusCode);
        Assert.Equal(1, body.GetProperty("continuingBookings").GetInt32());
        Assert.Empty(body.GetProperty("cancelledBookings").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, publicPage.StatusCode);
        Assert.NotEqual(HttpStatusCode.Created, newBooking.StatusCode);
        Assert.Equal(HttpStatusCode.OK, travel.StatusCode);
        Assert.Equal("Approved", (await Json(reactivated)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        var owner = await _factory.WithDbValueAsync(db => db.Set<User>().AsNoTracking().SingleAsync(u => u.Id == worker.Account.UserId));
        Assert.Equal(UserStatus.Active, owner.Status); // the person's account is untouched
    }

    [DatabaseFact]
    public async Task Provider_search_finds_a_company_by_registration_number_and_hides_money_without_payments_view()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var company = await world.CompanyAsync(freeMembers: 1);
        var registration = await _factory.WithDbValueAsync(db => db.Set<CompanyProfile>().AsNoTracking()
            .Where(c => c.ProviderId == company.Provider.Id).Select(c => c.RegistrationNo).SingleAsync());
        var viewer = await TestAccounts.StaffAsync(_factory, "users.view");
        var money = await TestAccounts.StaffAsync(_factory, "users.view", "payments.view");

        var found = await Json(await _client.SendAsync(viewer, HttpMethod.Post, $"{Providers}/search", new { q = registration }));
        var plain = await Json(await _client.Get(viewer, $"{Providers}/{company.Provider.PublicId}"));
        var full = await Json(await _client.Get(money, $"{Providers}/{company.Provider.PublicId}"));
        var tooShort = await _client.SendAsync(viewer, HttpMethod.Post, $"{Providers}/search", new { q = "V" });

        var item = Assert.Single(found.GetProperty("items").EnumerateArray());
        Assert.Equal("Company", item.GetProperty("type").GetString());
        Assert.True(item.GetProperty("memberCount").GetInt32() >= 1);
        Assert.Equal(registration, plain.GetProperty("company").GetProperty("registrationNo").GetString());
        Assert.NotEmpty(plain.GetProperty("company").GetProperty("members").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, plain.GetProperty("earnings").ValueKind);
        Assert.Equal(JsonValueKind.Object, full.GetProperty("earnings").ValueKind);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooShort.StatusCode);
        Assert.Equal(2, await AuditCountAsync("provider.view", company.Provider.PublicId));
    }

    // ---------- helpers ----------

    private Task<HttpResponseMessage> Search(TestAccount admin, object body) =>
        _client.SendAsync(admin, HttpMethod.Post, $"{Users}/search", body);

    private Task<HttpResponseMessage> Act(TestAccount admin, Guid userId, string action, object body, string etag) =>
        _client.SendAsync(admin, HttpMethod.Post, $"{Users}/{userId}/{action}", body, idempotencyKey: true, ifMatch: etag);

    private Task<HttpResponseMessage> ProviderAct(TestAccount admin, Guid providerId, string action, object body, string etag) =>
        _client.SendAsync(admin, HttpMethod.Post, $"{Providers}/{providerId}/{action}", body, idempotencyKey: true, ifMatch: etag);

    private async Task<string> ETagAsync(TestAccount admin, Guid userId)
    {
        var response = await _client.Get(admin, $"{Users}/{userId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return response.Headers.ETag!.Tag.Trim('"');
    }

    private Task<string> PhoneOfAsync(long userId) =>
        _factory.WithDbValueAsync(db => db.Set<User>().AsNoTracking().Where(u => u.Id == userId)
            .Select(u => u.PhoneNumber!).SingleAsync());

    private Task<int> AuditCountAsync(string action, Guid entityId) =>
        _factory.WithDbValueAsync(db => db.Set<AuditLog>().AsNoTracking()
            .CountAsync(a => a.Action == action && a.EntityId == entityId.ToString()));
}
