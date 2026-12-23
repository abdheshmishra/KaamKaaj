using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Notifications;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Tests.Database;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Identity;

/// <summary>
/// Staff accounts and permissions for admins (§15, step 10.1, D-114): create with an emailed set-up link, edit
/// permissions (applied on the member's next call), deactivate, reactivate, reset password, and the safeguards (no
/// changes to your own account, role / permission fit, duplicates, stale ETag). Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class StaffAdminTests : IDisposable
{
    private const string StaffUrl = "/api/v1/admin/staff";
    private static readonly string[] SupportSet = ["cases.assigned", "bookings.view-limited", "chat.read-for-assigned-case"];
    private static readonly object Reason = new { text = "New support agent starting this week." };

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public StaffAdminTests()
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
    public async Task The_permission_catalogue_lists_every_code_with_its_group_and_role()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "staff.manage");
        var outsider = await TestAccounts.StaffAsync(_factory, "dashboard.view");

        var body = await Json(await _client.Get(admin, "/api/v1/admin/permissions"));
        var items = body.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(25, items.Count);
        var support = items.Where(i => i.GetProperty("role").GetString() == "SupportAgent")
            .Select(i => i.GetProperty("code").GetString()).Order().ToArray();
        Assert.Equal(SupportSet.Order().ToArray(), support);
        Assert.Contains(items, i => i.GetProperty("code").GetString() == "cases.assign"
                                    && i.GetProperty("role").GetString() == "Admin");
        Assert.Equal("Staff", items.Single(i => i.GetProperty("code").GetString() == "staff.manage")
            .GetProperty("group").GetString());

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.Get(outsider, "/api/v1/admin/permissions")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.Get(outsider, StaffUrl)).StatusCode);
    }

    [DatabaseFact]
    public async Task A_support_agent_is_created_and_sets_a_password_from_the_emailed_link_once()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "staff.manage");
        var email = $"agent-{Guid.NewGuid():N}@example.com";

        var response = await _client.Post(admin, StaffUrl, NewStaff(email, "SupportAgent", SupportSet));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("pl_", raw, StringComparison.Ordinal); // no token in the answer
        var body = JsonDocument.Parse(raw).RootElement;
        Assert.Equal(email, body.GetProperty("setupLinkSentTo").GetString());
        var staff = body.GetProperty("staff");
        Assert.Equal("SupportAgent", staff.GetProperty("role").GetString());
        Assert.True(staff.GetProperty("passwordSetupPending").GetBoolean());
        Assert.Equal(SupportSet.Order().ToArray(),
            staff.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()).Order().ToArray());
        var id = staff.GetProperty("userPublicId").GetGuid();

        // The email goes out through the outbox; afterwards the stored row no longer holds the link.
        await ProcessOutboxAsync();
        var token = _factory.Email.LastLinkTokenFor(email);
        Assert.StartsWith("pl_", token, StringComparison.Ordinal);
        await _factory.WithDbAsync(async db =>
        {
            var rows = await db.Set<OutboxMessage>().Where(m => m.MessageType == StaffLinkMailer.MessageType
                                                                && m.Channel == OutboxChannel.Email).ToListAsync();
            Assert.DoesNotContain(rows, r => r.PayloadJson.Contains(token, StringComparison.Ordinal));
            var audit = await db.Set<AuditLog>().SingleAsync(a => a.Action == "staff.create" && a.EntityId == id.ToString());
            Assert.Equal(admin.UserId, audit.ActorUserId);
            Assert.Equal("New support agent starting this week.", audit.Note);
            Assert.DoesNotContain(token, audit.AfterJson!, StringComparison.Ordinal);
        });

        var set = await _client.PostAsJsonAsync("/api/v1/auth/staff/password",
            new { token, newPassword = "A long password 123!" });
        Assert.Equal(HttpStatusCode.NoContent, set.StatusCode);
        var again = await _client.PostAsJsonAsync("/api/v1/auth/staff/password",
            new { token, newPassword = "Another long password 4!" });
        Assert.NotEqual(HttpStatusCode.NoContent, again.StatusCode);

        var detail = await Json(await _client.Get(admin, $"{StaffUrl}/{id}"));
        Assert.False(detail.GetProperty("passwordSetupPending").GetBoolean());
        Assert.Equal(3, detail.GetProperty("permissionHistory").GetArrayLength());
    }

    [DatabaseFact]
    public async Task Creating_staff_refuses_a_wrong_permission_set_a_duplicate_email_and_a_missing_reason()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "staff.manage");
        var email = $"agent-{Guid.NewGuid():N}@example.com";

        var wrong = await _client.Post(admin, StaffUrl, NewStaff(email, "SupportAgent", [.. SupportSet, "refunds.approve"]));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, wrong.StatusCode);
        Assert.Equal("ROLE_PERMISSION_MISMATCH", await Code(wrong));
        var adminWithSupport = await _client.Post(admin, StaffUrl, NewStaff(email, "Admin", ["cases.assigned"]));
        Assert.Equal("ROLE_PERMISSION_MISMATCH", await Code(adminWithSupport));
        var unknown = await _client.Post(admin, StaffUrl, NewStaff(email, "Admin", ["money.print"]));
        Assert.Equal("ROLE_PERMISSION_MISMATCH", await Code(unknown));
        var noReason = await _client.Post(admin, StaffUrl, new
        {
            fullName = "Mina Gurung", email, phoneNumber = AuthApiFactory.RandomPhone(), role = "Admin",
            permissions = new[] { "reports.view" },
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, noReason.StatusCode);

        Assert.Equal(HttpStatusCode.Created, (await _client.Post(admin, StaffUrl, NewStaff(email, "Admin", ["reports.view"]))).StatusCode);
        var duplicate = await _client.Post(admin, StaffUrl, NewStaff(email, "Admin", ["reports.view"]));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("DUPLICATE_EMAIL", await Code(duplicate));
    }

    [DatabaseFact]
    public async Task A_removed_permission_stops_working_on_the_members_next_call()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "staff.manage");
        var member = await TestAccounts.StaffAsync(_factory, "audit.view", "reports.view");
        var auditUrl = $"/api/v1/admin/audit-logs?from={Today()}&to={Today()}";
        Assert.Equal(HttpStatusCode.OK, (await _client.Get(member, auditUrl)).StatusCode);

        var (detail, etag) = await DetailAsync(admin, member.PublicId);
        var response = await _client.SendAsync(admin, HttpMethod.Put, $"{StaffUrl}/{member.PublicId}", new
        {
            fullName = "Test Admin", phoneNumber = detail.GetProperty("phoneNumber").GetString(),
            permissions = new[] { "reports.view", "dashboard.view" }, reason = new { text = "Moved to the reports team." },
        }, idempotencyKey: true, ifMatch: etag);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Json(response);
        Assert.Equal(["dashboard.view"], body.GetProperty("added").EnumerateArray().Select(a => a.GetString()!).ToArray());
        Assert.Equal(["audit.view"], body.GetProperty("removed").EnumerateArray().Select(a => a.GetString()!).ToArray());
        Assert.Contains(body.GetProperty("staff").GetProperty("permissionHistory").EnumerateArray(),
            h => h.GetProperty("code").GetString() == "audit.view" && h.GetProperty("revokedAtUtc").ValueKind != JsonValueKind.Null);

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.Get(member, auditUrl)).StatusCode);

        // The old ETag no longer matches.
        var stale = await _client.SendAsync(admin, HttpMethod.Put, $"{StaffUrl}/{member.PublicId}", new
        {
            fullName = "Test Admin", phoneNumber = detail.GetProperty("phoneNumber").GetString(),
            permissions = new[] { "reports.view" }, reason = new { text = "Trying again with old data." },
        }, idempotencyKey: true, ifMatch: etag);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
    }

    [DatabaseFact]
    public async Task Nobody_changes_deactivates_or_resets_their_own_account()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "staff.manage");
        var (detail, etag) = await DetailAsync(admin, admin.PublicId);
        Assert.True(detail.GetProperty("isMe").GetBoolean());

        var edit = await _client.SendAsync(admin, HttpMethod.Put, $"{StaffUrl}/{admin.PublicId}", new
        {
            fullName = "Test Admin", phoneNumber = detail.GetProperty("phoneNumber").GetString(),
            permissions = new[] { "staff.manage", "refunds.approve" }, reason = new { text = "Giving myself more rights." },
        }, idempotencyKey: true, ifMatch: etag);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, edit.StatusCode);
        Assert.Equal("SELF_PERMISSION_CHANGE", await Code(edit));

        foreach (var action in new[] { "deactivate", "reset-password" })
        {
            var self = await _client.SendAsync(admin, HttpMethod.Post, $"{StaffUrl}/{admin.PublicId}/{action}",
                new { reason = new { text = "Trying it on my own account." } }, idempotencyKey: true, ifMatch: etag);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, self.StatusCode);
            Assert.Equal("SELF_ACTION_NOT_ALLOWED", await Code(self));
        }
    }

    [DatabaseFact]
    public async Task Deactivating_ends_access_at_once_and_reactivating_sends_a_new_set_up_link()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "staff.manage");
        var member = await TestAccounts.StaffAsync(_factory, "reports.view", "audit.view");
        var auditUrl = $"/api/v1/admin/audit-logs?from={Today()}&to={Today()}";
        var (_, etag) = await DetailAsync(admin, member.PublicId);

        var off = await _client.SendAsync(admin, HttpMethod.Post, $"{StaffUrl}/{member.PublicId}/deactivate",
            new { reason = new { text = "Contract ended last Friday." } }, idempotencyKey: true, ifMatch: etag);
        Assert.Equal(HttpStatusCode.OK, off.StatusCode);
        var offBody = await Json(off);
        Assert.Equal("Deactivated", offBody.GetProperty("status").GetString());
        Assert.Equal(0, offBody.GetProperty("openCasesNeedingReassignment").GetInt32());
        Assert.NotEqual(HttpStatusCode.OK, (await _client.Get(member, auditUrl)).StatusCode);
        await _factory.WithDbAsync(async db =>
            Assert.False(await db.Set<UserSession>().AnyAsync(s => s.UserId == member.UserId && s.RevokedAt == null)));

        var etag2 = offBody.GetProperty("etag").GetString();
        var twice = await _client.SendAsync(admin, HttpMethod.Post, $"{StaffUrl}/{member.PublicId}/deactivate",
            new { reason = new { text = "Contract ended last Friday." } }, idempotencyKey: true, ifMatch: etag2);
        Assert.Equal("ALREADY_IN_STATE", await Code(twice));
        var reset = await _client.SendAsync(admin, HttpMethod.Post, $"{StaffUrl}/{member.PublicId}/reset-password",
            new { reason = new { text = "Forgot the password again." } }, idempotencyKey: true);
        Assert.Equal(HttpStatusCode.Conflict, reset.StatusCode);
        Assert.Equal("INVALID_STATE_TRANSITION", await Code(reset));

        var on = await _client.SendAsync(admin, HttpMethod.Post, $"{StaffUrl}/{member.PublicId}/reactivate",
            new { reason = new { text = "Rehired for December." } }, idempotencyKey: true, ifMatch: etag2);
        Assert.Equal(HttpStatusCode.OK, on.StatusCode);
        var onBody = await Json(on);
        Assert.Equal("Active", onBody.GetProperty("status").GetString());
        await ProcessOutboxAsync();
        var email = (await Json(await _client.Get(admin, $"{StaffUrl}/{member.PublicId}"))).GetProperty("email").GetString()!;
        Assert.StartsWith("pl_", _factory.Email.LastLinkTokenFor(email), StringComparison.Ordinal);

        var active = await _client.SendAsync(admin, HttpMethod.Post, $"{StaffUrl}/{member.PublicId}/reactivate",
            new { reason = new { text = "Rehired for December." } }, idempotencyKey: true,
            ifMatch: onBody.GetProperty("etag").GetString());
        Assert.Equal(HttpStatusCode.Conflict, active.StatusCode);
        await AssertAuditedAsync(member.PublicId, "staff.deactivate", "staff.reactivate");
    }

    [DatabaseFact]
    public async Task A_password_reset_ends_sessions_and_only_the_newest_link_works()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "staff.manage");
        var member = await TestAccounts.StaffAsync(_factory, "reports.view");
        var email = (await Json(await _client.Get(admin, $"{StaffUrl}/{member.PublicId}"))).GetProperty("email").GetString()!;
        var url = $"{StaffUrl}/{member.PublicId}/reset-password";

        var first = await _client.SendAsync(admin, HttpMethod.Post, url,
            new { reason = new { text = "Lost the phone and the password." } }, idempotencyKey: true);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(1, (await Json(first)).GetProperty("sessionsEnded").GetInt32());
        await ProcessOutboxAsync();
        var oldToken = _factory.Email.LastLinkTokenFor(email);

        await _client.SendAsync(admin, HttpMethod.Post, url,
            new { reason = new { text = "Sent a second link by request." } }, idempotencyKey: true);
        await ProcessOutboxAsync();
        var newToken = _factory.Email.LastLinkTokenFor(email);
        Assert.NotEqual(oldToken, newToken);
        Assert.NotEqual(HttpStatusCode.OK, (await _client.GetAsync($"/api/v1/auth/staff/password-links/{oldToken}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/api/v1/auth/staff/password-links/{newToken}")).StatusCode);
        await AssertAuditedAsync(member.PublicId, "staff.reset-password");
    }

    [DatabaseFact]
    public async Task The_staff_list_shows_the_caller_and_filters_by_role()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "staff.manage");
        await _client.Post(admin, StaffUrl, NewStaff($"agent-{Guid.NewGuid():N}@example.com", "SupportAgent", SupportSet));

        var agents = await Json(await _client.Get(admin, $"{StaffUrl}?role=SupportAgent&pageSize=100"));
        Assert.All(agents.GetProperty("items").EnumerateArray(), i => Assert.Equal("SupportAgent", i.GetProperty("role").GetString()));
        Assert.True(agents.GetProperty("totalCount").GetInt32() >= 1);
        var all = await Json(await _client.Get(admin, $"{StaffUrl}?status=Active&pageSize=100&page=1"));
        var total = all.GetProperty("totalCount").GetInt32();
        var me = false;
        for (var page = 1; !me && (page - 1) * 100 < total; page++)
        {
            var items = await Json(await _client.Get(admin, $"{StaffUrl}?status=Active&pageSize=100&page={page}"));
            me = items.GetProperty("items").EnumerateArray().Any(i => i.GetProperty("isMe").GetBoolean());
        }

        Assert.True(me);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.Get(admin, $"{StaffUrl}?role=Boss")).StatusCode);
    }

    // ---------- helpers ----------

    private static object NewStaff(string email, string role, string[] permissions) => new
    {
        fullName = "Mina Gurung", email, phoneNumber = AuthApiFactory.RandomPhone(), role, permissions, reason = Reason,
    };

    private static string Today() => DateOnly.FromDateTime(DateTime.UtcNow.AddMinutes(345)).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private async Task<(JsonElement Detail, string Etag)> DetailAsync(TestAccount admin, Guid id)
    {
        var response = await _client.Get(admin, $"{StaffUrl}/{id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await Json(response), response.Headers.ETag!.Tag.Trim('"'));
    }

    private async Task ProcessOutboxAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessDueAsync(default);
    }

    private Task AssertAuditedAsync(Guid userId, params string[] actions) =>
        _factory.WithDbAsync(async db =>
        {
            foreach (var action in actions)
            {
                Assert.True(await db.Set<AuditLog>().AnyAsync(a => a.Action == action && a.EntityId == userId.ToString()),
                    "missing audit " + action);
            }
        });
}
