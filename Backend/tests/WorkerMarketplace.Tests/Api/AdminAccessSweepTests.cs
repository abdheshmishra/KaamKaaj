using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;

namespace WorkerMarketplace.Tests.Api;

/// <summary>
/// The sweep of step 10.1 (D-114) over every admin and support endpoint the API has: each one names a staff
/// permission, each is refused (403) to a staff member who has every permission but that one, and each action that
/// changes something has the audit entry it writes on record here — so a new admin action can't be added without a
/// permission and an audit entry. Rerun as phases add endpoints; the lists grow with them.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed partial class AdminAccessSweepTests : IDisposable
{
    private const string StaffPrefix = "Staff:";

    /// <summary>
    /// Every admin / support action that changes something, and the audit action it writes (searches and previews
    /// only read). The test checks each name is written somewhere in the application code.
    /// </summary>
    private static readonly Dictionary<string, string> AuditedActions = new(StringComparer.Ordinal)
    {
        ["POST admin/areas/disable"] = "area.disable",
        ["POST admin/areas/enable"] = "area.enable",
        ["POST admin/bookings/{id:guid}/cancel"] = "booking.cancel",
        ["POST admin/bookings/{id:guid}/complete-manual"] = "booking.complete-manual",
        ["POST admin/cases/assign"] = "case.assign",
        ["POST admin/cases/{id:guid}/assign"] = "case.assign",
        ["POST admin/cases/{id:guid}/close"] = "case.close",
        ["POST admin/cases/{id:guid}/notes"] = "case.note",
        ["POST admin/cases/{id:guid}/reject"] = "case.reject",
        ["POST admin/cases/{id:guid}/request-info"] = "case.request-info",
        ["POST admin/cases/{id:guid}/resolve"] = "case.resolve",
        ["POST admin/cases/{id:guid}/start-review"] = "case.start-review",
        ["POST admin/catalog/categories"] = "catalog.category.create",
        ["POST admin/catalog/categories/{id:guid}/activate"] = "catalog.category.activate",
        ["POST admin/catalog/categories/{id:guid}/deactivate"] = "catalog.category.deactivate",
        ["POST admin/catalog/services"] = "catalog.service.create",
        ["POST admin/catalog/services/{id:guid}/activate"] = "catalog.service.activate",
        ["POST admin/catalog/services/{id:guid}/deactivate"] = "catalog.service.deactivate",
        ["POST admin/commission-rules"] = "commission.change",
        ["POST admin/fraud-flags"] = "fraud-flag.create",
        ["POST admin/fraud-flags/{id:guid}/close"] = "fraud-flag.close",
        ["POST admin/fraud-flags/{id:guid}/notes"] = "fraud-flag.note",
        ["POST admin/kyc-applications/{id:guid}/approve"] = "kyc.approve",
        ["POST admin/kyc-applications/{id:guid}/checks"] = "kyc.check",
        ["POST admin/kyc-applications/{id:guid}/reject"] = "kyc.reject",
        ["POST admin/kyc-applications/{id:guid}/request-changes"] = "kyc.request-changes",
        ["POST admin/kyc-applications/{id:guid}/start-review"] = "kyc.start-review",
        ["POST admin/payments/reconciliation/run"] = "reconciliation.run",
        ["POST admin/payments/reconciliation/{exceptionId:guid}/resolve"] = "reconciliation.resolve",
        ["POST admin/payouts/runs/{runId:guid}/cancel"] = "payout-run.cancel",
        ["POST admin/payout-accounts/{accountId:guid}/accept"] = "payout-account.accept",
        ["POST admin/payout-accounts/{accountId:guid}/reject"] = "payout-account.reject",
        ["POST admin/payouts/runs"] = "payout-run.create",
        ["POST admin/payouts/runs/{runId:guid}/approve"] = "payout-run.approve",
        ["POST admin/payouts/runs/{runId:guid}/lines/{lineId:guid}/mark-failed"] = "payout.mark-failed",
        ["POST admin/payouts/runs/{runId:guid}/lines/{lineId:guid}/record-transfer"] = "payout.record-transfer",
        ["POST admin/payouts/runs/{runId:guid}/mark-paid"] = "payout-run.mark-paid",
        ["POST admin/payouts/settlements"] = "settlement.record",
        ["POST admin/providers/{id:guid}/badges"] = "badge.grant",
        ["POST admin/providers/{id:guid}/badges/{badgeId:guid}/revoke"] = "badge.revoke",
        ["POST admin/providers/{id:guid}/reactivate"] = "provider.reactivate",
        ["POST admin/providers/{id:guid}/suspend"] = "provider.suspend",
        ["POST admin/reason-codes"] = "reason-code.create",
        ["POST admin/refunds/{refundId:guid}/approve"] = "refund.approve",
        ["POST admin/refunds/{refundId:guid}/decline"] = "refund.decline",
        ["POST admin/refunds/{refundId:guid}/record-manual"] = "refund.record-manual",
        ["POST admin/reviews/{id:guid}/hide"] = "review.hide",
        ["POST admin/reviews/{id:guid}/reply/hide"] = "review-reply.hide",
        ["POST admin/reviews/{id:guid}/reply/unhide"] = "review-reply.unhide",
        ["POST admin/reviews/{id:guid}/unhide"] = "review.unhide",
        ["POST admin/staff"] = "staff.create",
        ["POST admin/staff/{id:guid}/deactivate"] = "staff.deactivate",
        ["POST admin/staff/{id:guid}/reactivate"] = "staff.reactivate",
        ["POST admin/staff/{id:guid}/reset-password"] = "staff.reset-password",
        ["POST admin/users/{id:guid}/reactivate"] = "user.reactivate",
        ["POST admin/users/{id:guid}/restrict"] = "user.restrict",
        ["POST admin/users/{id:guid}/reveal-phone"] = "user.reveal-phone",
        ["POST admin/users/{id:guid}/suspend"] = "user.suspend",
        ["POST support/cases/{id:guid}/escalate"] = "case.escalate",
        ["POST support/cases/{id:guid}/notes"] = "case.note",
        ["POST support/cases/{id:guid}/recommend"] = "case.recommend",
        ["POST support/cases/{id:guid}/request-info"] = "case.request-info",
        ["PUT admin/catalog/categories/order"] = "catalog.category.reorder",
        ["PUT admin/catalog/categories/{id:guid}"] = "catalog.category.update",
        ["PUT admin/catalog/services/order"] = "catalog.service.reorder",
        ["PUT admin/catalog/services/{id:guid}"] = "catalog.service.update",
        ["PUT admin/pricing-rules/{serviceId:guid}"] = "pricing.update",
        ["PUT admin/reason-codes/{listCode}/{code}"] = "reason-code.update",
        ["PUT admin/settings"] = "settings.change",
        ["PUT admin/staff/{id:guid}"] = "staff.update",
    };

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public AdminAccessSweepTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private sealed record StaffEndpoint(string Method, string Route, IReadOnlyList<string> Permissions)
    {
        public string Key => $"{Method} {Route}";
    }

    private List<StaffEndpoint> StaffEndpoints()
    {
        var source = _factory.Services.GetRequiredService<EndpointDataSource>();
        var found = new List<StaffEndpoint>();
        foreach (var endpoint in source.Endpoints.OfType<RouteEndpoint>())
        {
            var route = endpoint.RoutePattern.RawText ?? "";
            var short_ = route.Replace("api/v{version:apiVersion}/", "", StringComparison.Ordinal);
            if (!short_.StartsWith("admin/", StringComparison.Ordinal) && !short_.StartsWith("support/", StringComparison.Ordinal))
            {
                continue;
            }

            var permissions = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
                .Select(a => a.Policy).OfType<string>()
                .Where(p => p.StartsWith(StaffPrefix, StringComparison.Ordinal))
                .Select(p => p[StaffPrefix.Length..]).Distinct().ToList();
            foreach (var method in endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"])
            {
                found.Add(new StaffEndpoint(method, short_, permissions));
            }
        }

        return found;
    }

    [DatabaseFact]
    public void Every_admin_and_support_endpoint_names_a_staff_permission()
    {
        var endpoints = StaffEndpoints();
        Assert.True(endpoints.Count > 50, $"only {endpoints.Count} admin endpoints found");
        var open = endpoints.Where(e => e.Permissions.Count == 0).Select(e => e.Key).ToList();
        Assert.True(open.Count == 0, "No staff permission: " + string.Join(", ", open));
    }

    [DatabaseFact]
    public async Task Every_admin_and_support_endpoint_refuses_staff_without_its_permission()
    {
        List<string> allCodes = [];
        await _factory.WithDbAsync(async db => allCodes = await db.Set<Permission>().Select(p => p.Code).ToListAsync());
        var accounts = new Dictionary<string, TestAccount>(StringComparer.Ordinal);
        var wrong = new List<string>();
        var checkedCount = 0;
        foreach (var endpoint in StaffEndpoints())
        {
            foreach (var missing in endpoint.Permissions)
            {
                if (!accounts.TryGetValue(missing, out var account))
                {
                    account = await TestAccounts.StaffAsync(_factory, [.. allCodes.Where(c => c != missing)]);
                    accounts[missing] = account;
                }

                var method = new HttpMethod(endpoint.Method);
                var response = await _client.SendAsync(account, method, "/api/v1/" + FillRoute(endpoint.Route),
                    method == HttpMethod.Get ? null : new { }, idempotencyKey: method != HttpMethod.Get, ifMatch: "x");
                checkedCount++;
                if (response.StatusCode != HttpStatusCode.Forbidden)
                {
                    wrong.Add($"{endpoint.Key} without {missing} → {(int)response.StatusCode}");
                }
            }
        }

        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
        Assert.True(checkedCount > 50);
    }

    [DatabaseFact]
    public void Every_admin_action_that_changes_something_writes_a_known_audit_entry()
    {
        var changing = StaffEndpoints()
            .Where(e => e.Method is "POST" or "PUT" or "PATCH" or "DELETE")
            .Where(e => !e.Route.EndsWith("/search", StringComparison.Ordinal)
                        && !e.Route.EndsWith("/preview", StringComparison.Ordinal))
            .Select(e => e.Key).Distinct().Order(StringComparer.Ordinal).ToList();
        var unlisted = changing.Where(k => !AuditedActions.ContainsKey(k)).ToList();
        Assert.True(unlisted.Count == 0, "Add these with their audit action:\n" + string.Join("\n", unlisted));
        var stale = AuditedActions.Keys.Where(k => !changing.Contains(k)).ToList();
        Assert.True(stale.Count == 0, "No longer exist: " + string.Join(", ", stale));

        var source = ApplicationSource();
        var notWritten = AuditedActions.Values.Distinct().Where(a => !source.Contains($"\"{a}\"", StringComparison.Ordinal)).ToList();
        Assert.True(notWritten.Count == 0, "Never written by the application: " + string.Join(", ", notWritten));
    }

    /// <summary>{id:guid} → a new Guid; {version} → 1; anything else → 1.</summary>
    private static string FillRoute(string route) =>
        RouteParameter().Replace(route, m => m.Value.Contains(":guid", StringComparison.Ordinal) ? Guid.NewGuid().ToString() : "1");

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex RouteParameter();

    /// <summary>All C# text of the application layer (where audit entries are written).</summary>
    private static string ApplicationSource()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "WorkerMarketplace.Application")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        var root = Path.Combine(dir.FullName, "src", "WorkerMarketplace.Application");
        return string.Join("\n", Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(File.ReadAllText));
    }
}
