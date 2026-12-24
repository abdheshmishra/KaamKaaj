using System.Net;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Trust;

/// <summary>
/// The two read-only lists the admin website's dialogs need (step 10.7, D-121): active reasons for any staff member,
/// and active support agents for whoever may assign cases. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class StaffPickerTests : IDisposable
{
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public StaffPickerTests()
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
    public async Task Any_staff_member_reads_active_reasons_but_customers_and_unknown_lists_are_refused()
    {
        var agent = await Agent("Reason Reader");
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);

        var restriction = await _client.Get(agent, "/api/v1/staff/reason-lists/restriction");
        var body = await Json(restriction);
        var unknown = await _client.Get(agent, "/api/v1/staff/reason-lists/no-such-list");
        var forCustomer = await _client.Get(customer, "/api/v1/staff/reason-lists/restriction");

        Assert.Equal(HttpStatusCode.OK, restriction.StatusCode);
        Assert.Equal("restriction", body.GetProperty("listCode").GetString());
        var codes = body.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("code").GetString()).ToList();
        Assert.Contains("safety-concern", codes);
        Assert.All(body.GetProperty("items").EnumerateArray(), i => Assert.False(string.IsNullOrEmpty(i.GetProperty("labelEn").GetString())));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forCustomer.StatusCode);
    }

    [DatabaseFact]
    public async Task Case_assigners_see_active_support_agents_with_open_counts_without_staff_management()
    {
        var agent = await Agent($"Agent {Guid.NewGuid():N}"[..20]);
        var assigner = await TestAccounts.StaffAsync(_factory, "cases.assign");
        var notSupport = await TestAccounts.StaffAsync(_factory, "disputes.view");

        var list = await _client.Get(assigner, "/api/v1/admin/cases/agents");
        var items = (await Json(list)).GetProperty("items").EnumerateArray().ToList();
        var forbidden = await _client.Get(notSupport, "/api/v1/admin/cases/agents");

        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var mine = items.Single(i => i.GetProperty("userPublicId").GetGuid() == agent.PublicId);
        Assert.Equal(0, mine.GetProperty("openCases").GetInt32());
        Assert.DoesNotContain(items, i => i.GetProperty("userPublicId").GetGuid() == notSupport.PublicId);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    private Task<TestAccount> Agent(string name) =>
        TestAccounts.CreateAsync(_factory, [RoleId.SupportAgent], staffPermissions: ["cases.assigned"],
            app: ClientApp.AdminWeb, activeRole: RoleId.SupportAgent, fullName: name);
}
