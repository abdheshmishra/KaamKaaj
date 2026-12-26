using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting.Internal;
using WorkerMarketplace.API.Identity;
using WorkerMarketplace.Application.Development;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Discovery;
using WorkerMarketplace.Tests.Identity;

namespace WorkerMarketplace.Tests.Development;

/// <summary>The development-only sample data (D-067): bookable by hand, fake by name, never twice, never in production.</summary>
public sealed class DevSampleDataTests : IDisposable
{
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public DevSampleDataTests()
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
    public async Task Sample_workers_can_be_found_for_a_sample_service_and_a_second_run_changes_nothing()
    {
        var first = await SeedAsync();
        var second = await SeedAsync();

        // A developer's database may already hold the sample data; then the first run is already a no-op.
        Assert.True(first.AlreadyPresent || first == new DevSampleDataResult(false, 5, 5, 3), first.ToString());
        Assert.True(second.AlreadyPresent);
        Assert.Equal(5, await _factory.WithDbValueAsync(db =>
            db.Set<Ward>().CountAsync(w => w.MunicipalityId == DevSampleData.MunicipalityId)));

        var (tapRepair, minPrice, maxPrice) = await _factory.WithDbValueAsync(db => db.Set<Service>()
            .Where(s => s.NameEn == "Tap repair (sample)")
            .Select(s => new Tuple<Guid, decimal, decimal>(s.PublicId, s.MinPrice!.Value, s.MaxPrice!.Value))
            .SingleAsync());
        var ward = await _factory.WithDbValueAsync(db => db.Set<Ward>()
            .Where(w => w.MunicipalityId == DevSampleData.MunicipalityId && w.WardNo == 1).Select(w => w.Id)
            .SingleAsync());
        // The shared dev database may hold sample bookings (browser checks), so look for a free hour in the next days.
        var tomorrow = DateOnly.FromDateTime(_factory.Clock.UtcNow.UtcDateTime.AddMinutes(345)).AddDays(1);
        List<JsonElement> items = [];
        foreach (var day in Enumerable.Range(0, 3).Select(tomorrow.AddDays))
        {
            foreach (var hour in new[] { "10:00", "11:00", "13:00", "14:00", "15:00" })
            {
                var end = TimeOnly.Parse(hour, CultureInfo.InvariantCulture).AddHours(1).ToString("HH:mm", CultureInfo.InvariantCulture);
                var response = await _client.GetAsync(
                    $"/api/v1/providers/search?serviceId={tapRepair}&wardId={ward}"
                    + $"&slotStartUtc={SearchTestWorld.Iso(SearchTestWorld.NepalTimeToUtc(day, hour))}"
                    + $"&slotEndUtc={SearchTestWorld.Iso(SearchTestWorld.NepalTimeToUtc(day, end))}");
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                items = body.RootElement.GetProperty("items").EnumerateArray().Select(i => i.Clone()).ToList();
                if (items.Count == 3)
                {
                    break;
                }
            }

            if (items.Count == 3)
            {
                break;
            }
        }

        Assert.Equal(3, items.Count);
        Assert.All(items, item =>
        {
            Assert.EndsWith("(sample)", item.GetProperty("displayName").GetString(), StringComparison.Ordinal);
            Assert.InRange(item.GetProperty("rate").GetDecimal(), minPrice, maxPrice);
        });
    }

    [DatabaseFact]
    public async Task Sample_workers_have_the_worker_role_and_a_later_run_gives_back_a_missing_one()
    {
        await SeedAsync();
        string[] phones = ["+9779800000101", "+9779800000102", "+9779800000103"];
        Task<int> WorkersWithRoleAsync() => _factory.WithDbValueAsync(db => db.Set<UserRole>()
            .CountAsync(r => r.RoleId == RoleId.IndividualWorker && r.RevokedAt == null
                && db.Set<User>().Any(u => u.Id == r.UserId && u.PhoneNumber != null && phones.Contains(u.PhoneNumber))));
        Assert.Equal(3, await WorkersWithRoleAsync());

        // Data seeded before the fix had no roles: simulate that for one worker.
        await _factory.WithDbAsync(async db =>
        {
            var role = await db.Set<UserRole>().SingleAsync(r => r.RoleId == RoleId.IndividualWorker
                && db.Set<User>().Any(u => u.Id == r.UserId && u.PhoneNumber == "+9779800000101"));
            role.RevokedAt = _factory.Clock.UtcNow.UtcDateTime;
            await db.SaveChangesAsync();
        });
        Assert.Equal(2, await WorkersWithRoleAsync());

        var again = await SeedAsync();
        Assert.True(again.AlreadyPresent);
        Assert.Equal(1, again.RolesAdded);
        Assert.Equal(3, await WorkersWithRoleAsync());
    }

    [DatabaseFact]
    public async Task Every_sample_rate_is_inside_its_service_range_and_quotation_services_have_none()
    {
        await SeedAsync();

        var offers = await _factory.WithDbValueAsync(db => (
                from offer in db.Set<ProviderService>()
                join service in db.Set<Service>() on offer.ServiceId equals service.Id
                join provider in db.Set<Provider>() on offer.ProviderId equals provider.Id
                join user in db.Set<User>() on provider.OwnerUserId equals user.Id
                // Only the three sample workers: people who signed up on the dev site may offer sample services too.
                where service.NameEn.EndsWith("(sample)")
                    && (user.PhoneNumber == "+9779800000101" || user.PhoneNumber == "+9779800000102" || user.PhoneNumber == "+9779800000103")
                select new { service.BookingMode, service.MinPrice, service.MaxPrice, offer.Rate })
            .ToListAsync());

        Assert.Equal(15, offers.Count);
        Assert.All(offers, o =>
        {
            if (o.BookingMode == BookingMode.Quotation)
            {
                Assert.Null(o.Rate);
            }
            else
            {
                Assert.InRange(o.Rate!.Value, o.MinPrice!.Value, o.MaxPrice!.Value);
            }
        });
    }

    [Theory]
    [InlineData("Development", true)]
    [InlineData("HostedTest", true)]
    [InlineData("Staging", false)]
    [InlineData("Production", false)]
    public void The_command_only_runs_in_development_and_on_the_trial_server(string environment, bool allowed) =>
        Assert.Equal(allowed, DevDataCommand.CanRunIn(new HostingEnvironment { EnvironmentName = environment }));

    [DatabaseFact]
    public async Task Without_people_nobody_with_a_phone_number_is_added()
    {
        var before = await _factory.WithDbValueAsync(db => db.Set<User>().CountAsync());
        await using var scope = _factory.Services.CreateAsyncScope();

        var result = await scope.ServiceProvider.GetRequiredService<DevSampleData>()
            .SeedAsync(CancellationToken.None, withPeople: false);

        Assert.False(result.CompanyAdded);
        Assert.Equal(0, result.Workers);
        Assert.Equal(before, await _factory.WithDbValueAsync(db => db.Set<User>().CountAsync()));
    }

    [DatabaseFact]
    public async Task Load_test_workers_are_added_once_like_the_sample_workers()
    {
        await SeedAsync();
        await using var scope = _factory.Services.CreateAsyncScope();
        var data = scope.ServiceProvider.GetRequiredService<DevSampleData>();

        var added = await data.AddLoadWorkersAsync(4, CancellationToken.None);
        var again = await data.AddLoadWorkersAsync(4, CancellationToken.None);
        var more = await data.AddLoadWorkersAsync(6, CancellationToken.None);

        Assert.Equal(4, added);
        Assert.Equal(0, again);
        Assert.Equal(2, more);
        var services = await _factory.WithDbValueAsync(db => db.Set<WorkerMarketplace.Core.Providers.ProviderService>()
            .CountAsync(s => db.Set<WorkerMarketplace.Core.Providers.Provider>()
                .Any(p => p.Id == s.ProviderId && p.DisplayName == "Load worker 6 (sample)"
                          && p.Status == WorkerMarketplace.Core.Providers.ProviderStatus.Approved)));
        Assert.Equal(5, services); // every sample service
    }

    private async Task<DevSampleDataResult> SeedAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<DevSampleData>().SeedAsync(CancellationToken.None);
    }
}
