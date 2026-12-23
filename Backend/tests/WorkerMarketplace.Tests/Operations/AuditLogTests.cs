using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Operations;

/// <summary>
/// Audit log for staff (§13, AD-14, step 10.1): date range required, filters, IP partly hidden in lists and full in the
/// detail, phone numbers masked, IP and free-text search only in a POST body, looking at the log is logged, and the
/// log can't be edited. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class AuditLogTests : IDisposable
{
    private const string Url = "/api/v1/admin/audit-logs";
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public AuditLogTests()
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
    public async Task A_date_range_is_required_and_only_audit_viewers_get_in()
    {
        var viewer = await TestAccounts.StaffAsync(_factory, "audit.view");
        var other = await TestAccounts.StaffAsync(_factory, "reports.view");

        foreach (var query in new[] { "", "?from=2026-12-10", "?from=2026-12-10&to=2026-12-01", "?from=2026-01-01&to=2026-12-01" })
        {
            var response = await _client.Get(viewer, Url + query);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            Assert.Equal("DATE_RANGE_INVALID", await Code(response));
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.Get(other, $"{Url}?from={Today}&to={Today}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.Get(other, $"{Url}/1")).StatusCode);
    }

    [DatabaseFact]
    public async Task Entries_are_found_by_filters_ip_and_text_with_private_details_masked()
    {
        var viewer = await TestAccounts.StaffAsync(_factory, "audit.view");
        var targetId = "WM-" + Guid.NewGuid().ToString("N")[..8];
        long id = 0;
        await _factory.WithDbAsync(async db =>
        {
            var entry = new AuditLog
            {
                OccurredAt = DateTime.UtcNow,
                ActorUserId = viewer.UserId,
                ActorRole = "Admin",
                Action = "booking.cancel",
                EntityType = "Booking",
                EntityId = targetId,
                AfterJson = """{"customerPhone":"+9779812345678","status":"Cancelled"}""",
                Note = "Customer unreachable for two hours after the agreed start time, worker waited outside.",
                IpAddress = "103.10.45.12",
                CorrelationId = "corr-123",
            };
            db.Add(entry);
            await db.SaveChangesAsync();
            id = entry.Id;
        });

        var list = await Json(await _client.Get(viewer, $"{Url}?from={Today}&to={Today}&action=booking.cancel&targetId={targetId}"));
        var item = Assert.Single(list.GetProperty("items").EnumerateArray());
        Assert.Equal(id.ToString(System.Globalization.CultureInfo.InvariantCulture), item.GetProperty("auditId").GetString());
        Assert.Equal("103.10.x.x", item.GetProperty("ipAddress").GetString());
        Assert.Equal("Test Admin", item.GetProperty("actor").GetProperty("name").GetString());
        Assert.EndsWith("…", item.GetProperty("reasonPreview").GetString(), StringComparison.Ordinal);

        var detail = await Json(await _client.Get(viewer, $"{Url}/{id}"));
        Assert.Equal("103.10.45.12", detail.GetProperty("ipAddress").GetString());
        Assert.Equal("corr-123", detail.GetProperty("correlationId").GetString());
        var after = detail.GetProperty("after").GetString()!;
        Assert.Contains("98XX-XXX-678", after, StringComparison.Ordinal);
        Assert.DoesNotContain("9812345678", after, StringComparison.Ordinal);

        var byIp = await Json(await _client.SendAsync(viewer, HttpMethod.Post, Url + "/search",
            new { ipAddress = "103.10.45.12", filters = new { from = Today, to = Today, targetId } }));
        Assert.Single(byIp.GetProperty("items").EnumerateArray());
        var byText = await Json(await _client.SendAsync(viewer, HttpMethod.Post, Url + "/search",
            new { q = "worker waited outside", filters = new { from = Today, to = Today } }));
        Assert.Contains(byText.GetProperty("items").EnumerateArray(), i => i.GetProperty("target").GetProperty("id").GetString() == targetId);
        var noMatch = await Json(await _client.SendAsync(viewer, HttpMethod.Post, Url + "/search",
            new { ipAddress = "10.0.0.1", filters = new { from = Today, to = Today, targetId } }));
        Assert.Equal(0, noMatch.GetProperty("totalCount").GetInt32());

        // Looking at the log is logged (2 lists + 3 searches + 1 detail), without the IP or words searched for.
        await _factory.WithDbAsync(async db =>
        {
            var views = await db.Set<AuditLog>().Where(a => a.Action == "audit.view" && a.ActorUserId == viewer.UserId).ToListAsync();
            Assert.Equal(5, views.Count);
            Assert.DoesNotContain(views, v => (v.AfterJson ?? "").Contains("103.10", StringComparison.Ordinal)
                                              || (v.AfterJson ?? "").Contains("waited", StringComparison.Ordinal));
        });
    }

    [DatabaseFact]
    public async Task The_log_cannot_be_changed_and_unknown_entries_are_not_found()
    {
        var viewer = await TestAccounts.StaffAsync(_factory, "audit.view");
        Assert.Equal(HttpStatusCode.NotFound, (await _client.Get(viewer, $"{Url}/999999999999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.Get(viewer, $"{Url}/abc")).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed,
            (await _client.SendAsync(viewer, HttpMethod.Delete, $"{Url}/1", idempotencyKey: true)).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed,
            (await _client.SendAsync(viewer, HttpMethod.Put, $"{Url}/1", new { note = "x" }, idempotencyKey: true)).StatusCode);
    }

    private static string Today =>
        DateOnly.FromDateTime(DateTime.UtcNow.AddMinutes(345)).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}
