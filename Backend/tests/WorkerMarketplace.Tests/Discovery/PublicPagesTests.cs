using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using WorkerMarketplace.Tests.Providers;

namespace WorkerMarketplace.Tests.Discovery;

/// <summary>
/// Pages anyone can open: bookable times for a service, a provider's public profile and free times, and the area
/// picker; plus the provider's own preview. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class PublicPagesTests : IDisposable
{
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public PublicPagesTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ---------- bookable times ----------

    [DatabaseFact]
    public async Task Slots_start_on_the_half_hour_and_show_when_someone_is_free()
    {
        var world = await WorldAsync();
        await world.WorkerAsync("Hari T.");
        var day = world.NepalToday().AddDays(2);

        var body = await Json(await _client.GetAsync(SlotsUrl(world, day)));

        Assert.Equal(120, body.GetProperty("slotMinutes").GetInt32());
        Assert.Equal("Asia/Kathmandu", body.GetProperty("timeZone").GetString());
        var slots = body.GetProperty("slots").EnumerateArray().ToList();
        Assert.All(slots, slot => Assert.Matches("^[0-9]{2}:(00|30)$", slot.GetProperty("localStart").GetString()));
        Assert.True(SlotAt(slots, "10:00").GetProperty("hasAvailableProvider").GetBoolean());
        Assert.False(SlotAt(slots, "07:00").GetProperty("hasAvailableProvider").GetBoolean());
        Assert.False(SlotAt(slots, "16:30").GetProperty("hasAvailableProvider").GetBoolean()); // would end at 18:30
    }

    [DatabaseFact]
    public async Task Slots_are_longer_for_more_hours_and_only_for_the_next_two_weeks()
    {
        var world = await WorldAsync();
        var perHour = await world.PerHourServiceAsync();
        var day = world.NepalToday().AddDays(2);

        var threeHours = await Json(await _client.GetAsync(SlotsUrl(world, day, perHour) + "&quantity=3"));
        var tooFar = await _client.GetAsync(SlotsUrl(world, world.NepalToday().AddDays(15)));
        var quotation = await _client.GetAsync(SlotsUrl(world, day, world.Data.QuotationService));

        Assert.Equal(180, threeHours.GetProperty("slotMinutes").GetInt32());
        Assert.Equal("DATE_OUT_OF_WINDOW", await FieldCode(tooFar));
        Assert.Equal("SERVICE_NOT_FIXED_PRICE", await FieldCode(quotation));
    }

    // ---------- public profile ----------

    [DatabaseFact]
    public async Task Public_profile_shows_no_private_details()
    {
        var world = await WorldAsync();
        var worker = await world.WorkerAsync("Hari T.", rating: 4.6m, ratingCount: 23);
        await world.AddBadgeAsync(worker, BadgeType.IdVerified);
        await world.AddBadgeAsync(worker, BadgeType.SkillChecked, forTestCategory: true);

        var response = await _client.GetAsync($"/api/v1/providers/{worker.PublicId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Json(response);
        Assert.Equal("Hari T.", body.GetProperty("displayName").GetString());
        Assert.Equal(4.6m, body.GetProperty("ratingAverage").GetDecimal());
        Assert.True(body.GetProperty("isBookable").GetBoolean());
        var skill = body.GetProperty("badges").EnumerateArray().Single(b => b.GetProperty("badge").GetString() == "SkillChecked");
        Assert.StartsWith("Test trade", skill.GetProperty("categoryName").GetString(), StringComparison.Ordinal);
        Assert.Equal(600, body.GetProperty("services")[0].GetProperty("rate").GetDecimal());
        Assert.Equal([1], body.GetProperty("areas")[0].GetProperty("wardNos").EnumerateArray().Select(w => w.GetInt32()));
        Assert.False(body.TryGetProperty("isListed", out _));
        var text = await response.Content.ReadAsStringAsync();
        foreach (var hidden in new[] { "phone", "legalFullName", "dateOfBirth", "Test Worker", "Patan" })
        {
            Assert.DoesNotContain(hidden, text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [DatabaseFact]
    public async Task Public_profile_hides_unapproved_providers_revoked_labels_and_out_of_range_services()
    {
        var world = await WorldAsync();
        var suspended = await world.WorkerAsync("Suspended S.");
        var draft = await world.WorkerAsync("Draft D.");
        var offDuty = await world.WorkerAsync("Resting R.");
        await world.ChangeProviderAsync(suspended, p => p.Status = ProviderStatus.Suspended);
        await world.ChangeProviderAsync(draft, p => p.Status = ProviderStatus.Draft);
        await world.ChangeProviderAsync(offDuty, p => p.IsOnDuty = false);
        await world.AddBadgeAsync(offDuty, BadgeType.IdVerified);
        await world.ChangeRateAsync(offDuty, s => s.RateStatus = RateStatus.OutOfRange);
        await _factory.WithDbAsync(async db =>
        {
            var badge = await db.Set<ProviderBadge>().SingleAsync(b => b.ProviderId == offDuty.Id);
            badge.RevokedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        });

        var suspendedAnswer = await _client.GetAsync($"/api/v1/providers/{suspended.PublicId}");
        var draftAnswer = await _client.GetAsync($"/api/v1/providers/{draft.PublicId}");
        var resting = await Json(await _client.GetAsync($"/api/v1/providers/{offDuty.PublicId}"));

        Assert.Equal(HttpStatusCode.NotFound, suspendedAnswer.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, draftAnswer.StatusCode);
        Assert.False(resting.GetProperty("isBookable").GetBoolean());
        Assert.Empty(resting.GetProperty("badges").EnumerateArray());
        Assert.Empty(resting.GetProperty("services").EnumerateArray());
    }

    // ---------- free times ----------

    [DatabaseFact]
    public async Task Free_times_skip_days_off_and_respect_the_limit()
    {
        var world = await WorldAsync();
        var worker = await world.WorkerAsync("Hari T.");
        var from = world.NepalToday().AddDays(2);
        await world.AddDayOffAsync(worker, from);
        var url = FreeTimesUrl(world, worker, from, from.AddDays(1), world.Data.EnabledWard);

        var body = await Json(await _client.GetAsync(url + "&limit=3"));
        var otherWard = await Json(await _client.GetAsync(
            FreeTimesUrl(world, worker, from, from.AddDays(1), world.Data.SecondWard)));
        var tooLong = await _client.GetAsync(FreeTimesUrl(world, worker, from, from.AddDays(19), world.Data.EnabledWard));

        var slots = body.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(3, slots.Count);
        var firstLocalStart = slots[0].GetProperty("slotStartUtc").GetDateTime().AddMinutes(345);
        Assert.Equal(from.AddDays(1), DateOnly.FromDateTime(firstLocalStart)); // the day off is skipped
        Assert.Equal(8, firstLocalStart.Hour);
        Assert.Empty(otherWard.GetProperty("items").EnumerateArray());
        Assert.Equal("RANGE_TOO_LONG", await FieldCode(tooLong));
    }

    // ---------- the provider's own preview ----------

    [DatabaseFact]
    public async Task Preview_matches_the_public_profile_and_explains_why_not_bookable()
    {
        var world = await WorldAsync();
        var worker = await world.WorkerAsync("Hari T.");
        await world.ChangeProviderAsync(worker, p => p.IsOnDuty = false);
        var account = await SignedInAsync(worker.OwnerUserId, RoleId.IndividualWorker);
        var member = await TestAccounts.CreateAsync(_factory, [RoleId.Customer, RoleId.CompanyMember],
            app: ClientApp.ProviderApp, activeRole: RoleId.CompanyMember);

        var preview = await Json(await _client.SendAsync(account, HttpMethod.Get, "/api/v1/provider/public-preview"));
        var publicView = await Json(await _client.GetAsync($"/api/v1/providers/{worker.PublicId}"));
        var asMember = await _client.SendAsync(member, HttpMethod.Get, "/api/v1/provider/public-preview");

        Assert.True(preview.GetProperty("isListed").GetBoolean());
        Assert.Contains(preview.GetProperty("bookability").GetProperty("reasons").EnumerateArray(),
            reason => reason.GetString() == "OffDuty");
        foreach (var field in new[] { "displayName", "isBookable", "services", "areas", "badges", "isNew" })
        {
            Assert.Equal(publicView.GetProperty(field).ToString(), preview.GetProperty(field).ToString());
        }

        Assert.Equal(HttpStatusCode.Forbidden, asMember.StatusCode);
    }

    // ---------- area picker ----------

    [DatabaseFact]
    public async Task Area_picker_lists_open_areas_by_default_and_all_on_request()
    {
        await WorldAsync(); // adds the test province, district, municipality and three wards

        var provinces = await Json(await _client.GetAsync("/api/v1/geo/areas?level=Province"));
        var openWards = await Json(await _client.GetAsync("/api/v1/geo/areas?level=Ward&parentId=90001"));
        var allWards = await Json(await _client.GetAsync("/api/v1/geo/areas?level=Ward&parentId=90001&enabledOnly=false"));
        var nepali = await Json(await _client.SendAsync(null, HttpMethod.Get,
            "/api/v1/geo/areas?level=Ward&parentId=90001", language: "ne"));
        var municipalities = await Json(await _client.GetAsync("/api/v1/geo/areas?level=Municipality&parentId=9001"));
        var noParent = await _client.GetAsync("/api/v1/geo/areas?level=Ward");
        var unknownParent = await _client.GetAsync("/api/v1/geo/areas?level=Ward&parentId=12345678");

        Assert.Contains(provinces.GetProperty("items").EnumerateArray(), p => p.GetProperty("id").GetInt32() == 901
            && p.GetProperty("hasEnabledWards").GetBoolean());
        Assert.Equal([1, 2], WardNumbers(openWards));
        Assert.Equal([1, 2, 3], WardNumbers(allWards));
        Assert.Equal("वडा १", nepali.GetProperty("items")[0].GetProperty("name").GetString());
        Assert.Equal("Ward 1", nepali.GetProperty("items")[0].GetProperty("nameEn").GetString());
        Assert.Equal("Metropolitan", municipalities.GetProperty("items")[0].GetProperty("type").GetString());
        Assert.Equal("REQUIRED", await FieldCode(noParent));
        Assert.Equal(HttpStatusCode.NotFound, unknownParent.StatusCode);
    }

    // ---------- helpers ----------

    private async Task<SearchTestWorld> WorldAsync() =>
        new(_factory, await ProviderTestData.CreateAsync(_factory));

    private async Task<TestAccount> SignedInAsync(long userId, RoleId role)
    {
        var publicId = await _factory.WithDbValueAsync(db =>
            db.Set<User>().Where(u => u.Id == userId).Select(u => u.PublicId).SingleAsync());
        await _factory.WithDbAsync(async db =>
        {
            db.Add(new UserRole { UserId = userId, RoleId = role, GrantedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        });
        var account = new TestAccount(userId, publicId, Guid.Empty, "", "");
        return await TestAccounts.AddSessionAsync(_factory, account, ClientApp.ProviderApp, role);
    }

    private static string SlotsUrl(SearchTestWorld world, DateOnly day, Guid? service = null) =>
        $"/api/v1/catalog/services/{service ?? world.Data.FixedService}/slots"
        + $"?wardId={world.Data.EnabledWard}&date={day:yyyy-MM-dd}";

    private static string FreeTimesUrl(SearchTestWorld world, SeededProvider provider, DateOnly from, DateOnly to,
        int ward) =>
        $"/api/v1/providers/{provider.PublicId}/availability?serviceId={world.Data.FixedService}&wardId={ward}"
        + $"&from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}";

    private static JsonElement SlotAt(List<JsonElement> slots, string localStart) =>
        slots.Single(slot => slot.GetProperty("localStart").GetString() == localStart);

    private static List<int> WardNumbers(JsonElement list) =>
        list.GetProperty("items").EnumerateArray().Select(w => w.GetProperty("wardNo").GetInt32()).ToList();

    private static async Task<string?> FieldCode(HttpResponseMessage response)
    {
        var body = await Json(response);
        if (!body.TryGetProperty("errors", out var errors))
        {
            return body.GetProperty("code").GetString();
        }

        return errors.EnumerateObject().First().Value[0].GetString();
    }

    private static Task<JsonElement> Json(HttpResponseMessage response) => ProviderJourney.Json(response);
}
