using System.Net;
using System.Text.Json;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using WorkerMarketplace.Tests.Providers;

namespace WorkerMarketplace.Tests.Discovery;

/// <summary>
/// Customer search on the real SQL Server: only providers who can really do the job at the chosen time are listed.
/// Every test is rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class ProviderSearchTests : IDisposable
{
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public ProviderSearchTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ---------- who is found ----------

    [DatabaseFact]
    public async Task Approved_worker_who_signed_up_through_the_app_is_found_once_on_duty()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var journey = new ProviderJourney(_factory, _client, data);
        var reviewer = await TestAccounts.StaffAsync(_factory, "kyc.review");
        var (user, applicationId) = await journey.SubmittedIndividualAsync();
        await ApproveAsync(reviewer, applicationId);
        var worker = await TestAccounts.AddSessionAsync(_factory, user, ClientApp.ProviderApp, RoleId.IndividualWorker);
        var monday = NextWeekday(DayOfWeek.Monday);
        var url = SearchUrl(data, monday, "10:00", "12:00");

        var whileOffDuty = await Json(await _client.GetAsync(url));
        await GoOnDutyAsync(worker);
        var response = await _client.GetAsync(url);

        Assert.Equal(0, whileOffDuty.GetProperty("totalCount").GetInt32());
        var body = await Json(response);
        var item = Assert.Single(body.GetProperty("items").EnumerateArray());
        Assert.Equal("Ram K.", item.GetProperty("displayName").GetString());
        Assert.Equal(600, item.GetProperty("rate").GetDecimal());
        Assert.Equal(600, item.GetProperty("estimatedTotal").GetDecimal());
        Assert.True(item.GetProperty("isNew").GetBoolean());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("ratingAverage").ValueKind);
        Assert.Contains(item.GetProperty("badges").EnumerateArray(), b => b.GetString() == "IdVerified");
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("phone", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Karki", text, StringComparison.Ordinal);
    }

    [DatabaseFact]
    public async Task Worker_is_hidden_when_off_duty_on_a_day_off_or_outside_their_hours()
    {
        var world = await WorldAsync();
        var worker = await world.WorkerAsync("Hari T.");
        var day = world.NepalToday().AddDays(2);
        var inHours = SearchUrl(world.Data, day, "10:00", "12:00");

        var found = await CountAsync(inHours);
        var outsideHours = await CountAsync(SearchUrl(world.Data, day, "17:00", "19:00"));
        var otherWard = await CountAsync(SearchUrl(world.Data, day, "10:00", "12:00", ward: world.Data.SecondWard));
        await world.AddDayOffAsync(worker, day);
        var onDayOff = await CountAsync(inHours);
        var nextDay = await CountAsync(SearchUrl(world.Data, day.AddDays(1), "10:00", "12:00"));
        await world.ChangeProviderAsync(worker, p => p.IsOnDuty = false);
        var offDuty = await CountAsync(SearchUrl(world.Data, day.AddDays(1), "10:00", "12:00"));

        Assert.Equal(1, found);
        Assert.Equal(0, outsideHours);
        Assert.Equal(0, otherWard);
        Assert.Equal(0, onDayOff);
        Assert.Equal(1, nextDay);
        Assert.Equal(0, offDuty);
    }

    [DatabaseFact]
    public async Task Worker_is_hidden_when_restricted_suspended_waiting_on_an_id_change_or_rate_out_of_range()
    {
        var world = await WorldAsync();
        var restricted = await world.WorkerAsync("Restricted R.");
        var suspended = await world.WorkerAsync("Suspended S.");
        var idChange = await world.WorkerAsync("Changing C.");
        var outOfRange = await world.WorkerAsync("Range O.");
        var unapproved = await world.WorkerAsync("Waiting W.");
        await world.WorkerAsync("Visible V.");
        await world.ChangeOwnerAsync(restricted, u => u.Status = UserStatus.Restricted);
        await world.ChangeProviderAsync(suspended, p => p.Status = ProviderStatus.Suspended);
        await world.ChangeWorkerProfileAsync(idChange.OwnerUserId, w => w.IdChangePendingReview = true);
        await world.ChangeRateAsync(outOfRange, s => s.RateStatus = RateStatus.OutOfRange);
        await world.ChangeProviderAsync(unapproved, p => p.Status = ProviderStatus.Submitted);

        var body = await Json(await _client.GetAsync(SearchUrl(world.Data, world.NepalToday().AddDays(2), "10:00",
            "12:00")));

        Assert.Equal(["Visible V."], Names(body));
    }

    [DatabaseFact]
    public async Task Company_is_found_only_when_a_member_can_take_the_job()
    {
        var world = await WorldAsync();
        var company = await world.CompanyAsync("Sparkle Cleaners");
        var day = world.NepalToday().AddDays(2);
        var url = SearchUrl(world.Data, day, "10:00", "12:00");

        var withoutMembers = await CountAsync(url);
        var member = await world.AssignableMemberAsync(company);
        var withMember = await CountAsync(url);
        await world.SetMemberHoursAsync(company, member, "13:00", "17:00");
        var memberOutsideOwnHours = await CountAsync(url);
        var memberInsideOwnHours = await CountAsync(SearchUrl(world.Data, day, "14:00", "16:00"));
        await world.AddDayOffAsync(company, day);
        var companyClosed = await CountAsync(SearchUrl(world.Data, day, "14:00", "16:00"));

        Assert.Equal(0, withoutMembers);
        Assert.Equal(1, withMember);
        Assert.Equal(0, memberOutsideOwnHours);
        Assert.Equal(1, memberInsideOwnHours);
        Assert.Equal(0, companyClosed);
    }

    [DatabaseFact]
    public async Task Company_member_waiting_for_the_id_check_does_not_count()
    {
        var world = await WorldAsync();
        var company = await world.CompanyAsync("Valley Plumbers");
        var member = await world.AssignableMemberAsync(company);
        await world.ChangeWorkerProfileAsync(member, w => w.IdVerifiedAt = null);

        var count = await CountAsync(SearchUrl(world.Data, world.NepalToday().AddDays(2), "10:00", "12:00"));

        Assert.Equal(0, count);
    }

    // ---------- filters and order ----------

    [DatabaseFact]
    public async Task Filters_narrow_the_results()
    {
        var world = await WorldAsync();
        var cheap = await world.WorkerAsync("Cheap C.", rate: 450, rating: 3.9m, ratingCount: 10);
        var rated = await world.WorkerAsync("Rated R.", rate: 800, rating: 4.6m, ratingCount: 12);
        var company = await world.CompanyAsync("Team T.", rate: 700);
        await world.AssignableMemberAsync(company);
        await world.AddBadgeAsync(rated, BadgeType.SkillChecked, forTestCategory: true);
        await world.AddBadgeAsync(cheap, BadgeType.SkillChecked);
        var url = SearchUrl(world.Data, world.NepalToday().AddDays(2), "10:00", "12:00");

        var minRating = Names(await Json(await _client.GetAsync(url + "&minRating=4")));
        var companies = Names(await Json(await _client.GetAsync(url + "&type=Company")));
        var priceRange = Names(await Json(await _client.GetAsync(url + "&minPrice=500&maxPrice=750")));
        var skillChecked = Names(await Json(await _client.GetAsync(url + "&badges=SkillChecked")));
        var badRange = await _client.GetAsync(url + "&minPrice=800&maxPrice=500");

        Assert.Equal(["Rated R."], minRating);
        Assert.Equal(["Team T."], companies);
        Assert.Equal(["Team T."], priceRange);
        Assert.Equal(["Rated R."], skillChecked); // the other skill label is for a different category
        Assert.Equal("OUT_OF_RANGE", await FieldCode(badRange));
    }

    [DatabaseFact]
    public async Task Sorting_by_price_and_by_rating()
    {
        var world = await WorldAsync();
        await world.WorkerAsync("Mid M.", rate: 600, rating: 4.2m, ratingCount: 8);
        await world.WorkerAsync("New N.", rate: 450, rating: 5.0m, ratingCount: 2);
        await world.WorkerAsync("Top T.", rate: 850, rating: 4.8m, ratingCount: 30);
        var url = SearchUrl(world.Data, world.NepalToday().AddDays(2), "10:00", "12:00");

        var byPrice = Names(await Json(await _client.GetAsync(url + "&sort=price")));
        var byRating = await Json(await _client.GetAsync(url + "&sort=rating"));

        Assert.Equal(["New N.", "Mid M.", "Top T."], byPrice);
        Assert.Equal(["Top T.", "Mid M.", "New N."], Names(byRating));
        var newcomer = byRating.GetProperty("items")[2];
        Assert.Equal(JsonValueKind.Null, newcomer.GetProperty("ratingAverage").ValueKind);
        Assert.True(newcomer.GetProperty("isNew").GetBoolean());
    }

    [DatabaseFact]
    public async Task A_new_provider_gets_one_of_the_top_five_places_and_pages_keep_the_order()
    {
        var world = await WorldAsync();
        for (var index = 1; index <= 7; index++)
        {
            await world.WorkerAsync($"Rated {index}.", rating: 4.0m + (index / 10m), ratingCount: 20,
                completedJobs: index);
        }

        await world.WorkerAsync("Newcomer N.");
        var url = SearchUrl(world.Data, world.NepalToday().AddDays(2), "10:00", "12:00");

        var firstPage = await Json(await _client.GetAsync(url + "&limit=5"));
        var cursor = firstPage.GetProperty("nextCursor").GetString();
        var secondPage = await Json(await _client.GetAsync(url + "&limit=5&cursor=" + Uri.EscapeDataString(cursor!)));

        Assert.Equal(8, firstPage.GetProperty("totalCount").GetInt32());
        Assert.Contains("Newcomer N.", Names(firstPage));
        var allNames = Names(firstPage).Concat(Names(secondPage)).ToList();
        Assert.Equal(8, allNames.Distinct().Count());
        Assert.Equal(JsonValueKind.Null, secondPage.GetProperty("nextCursor").ValueKind);
    }

    // ---------- request checks ----------

    [DatabaseFact]
    public async Task Search_checks_the_service_ward_time_and_quantity()
    {
        var world = await WorldAsync();
        var perHour = await world.PerHourServiceAsync();
        var day = world.NepalToday().AddDays(2);
        var data = world.Data;

        var quotation = await _client.GetAsync(SearchUrl(data, day, "10:00", "12:00", service: data.QuotationService));
        var unknown = await _client.GetAsync(SearchUrl(data, day, "10:00", "12:00", service: Guid.NewGuid()));
        var disabledWard = await _client.GetAsync(SearchUrl(data, day, "10:00", "12:00", ward: data.DisabledWard));
        var offGrid = await _client.GetAsync(SearchUrl(data, day, "10:15", "12:15"));
        var past = await _client.GetAsync(SearchUrl(data, world.NepalToday().AddDays(-1), "10:00", "12:00"));
        var noHours = await _client.GetAsync(SearchUrl(data, day, "10:00", "12:00", service: perHour));
        var tooLong = await _client.GetAsync(SearchUrl(data, day, "06:00", "19:00", service: perHour) + "&quantity=13");
        var tooShort = await _client.GetAsync(SearchUrl(data, day, "10:00", "12:00", service: perHour) + "&quantity=1");
        var missing = await _client.GetAsync("/api/v1/providers/search?wardId=1");

        Assert.Equal("SERVICE_NOT_FIXED_PRICE", await FieldCode(quotation));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("AREA_NOT_ENABLED", await FieldCode(disabledWard));
        Assert.Equal("SLOT_NOT_ON_GRID", await FieldCode(offGrid));
        Assert.Equal("DATE_IN_PAST", await FieldCode(past));
        Assert.Equal("REQUIRED", await FieldCode(noHours));
        Assert.Equal("QUANTITY_TOO_LARGE", await FieldCode(tooLong));
        Assert.Equal("OUT_OF_RANGE", await FieldCode(tooShort));
        Assert.Equal("REQUIRED", await FieldCode(missing));
    }

    [DatabaseFact]
    public async Task Search_is_limited_to_sixty_requests_a_minute_from_one_address()
    {
        var answers = new List<HttpStatusCode>();
        for (var request = 0; request < 61; request++)
        {
            answers.Add((await _client.GetAsync("/api/v1/providers/search")).StatusCode);
        }

        Assert.All(answers.Take(60), status => Assert.NotEqual(HttpStatusCode.TooManyRequests, status));
        Assert.Equal(HttpStatusCode.TooManyRequests, answers[60]);
    }

    // ---------- helpers ----------

    private async Task<SearchTestWorld> WorldAsync() =>
        new(_factory, await ProviderTestData.CreateAsync(_factory));

    private async Task<int> CountAsync(string url) =>
        (await Json(await _client.GetAsync(url))).GetProperty("totalCount").GetInt32();

    private static List<string?> Names(JsonElement result) =>
        result.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("displayName").GetString()).ToList();

    private static string SearchUrl(ProviderTestData data, DateOnly day, string from, string to, int? ward = null,
        Guid? service = null) =>
        $"/api/v1/providers/search?serviceId={service ?? data.FixedService}&wardId={ward ?? data.EnabledWard}"
        + $"&slotStartUtc={SearchTestWorld.Iso(SearchTestWorld.NepalTimeToUtc(day, from))}"
        + $"&slotEndUtc={SearchTestWorld.Iso(SearchTestWorld.NepalTimeToUtc(day, to))}";

    /// <summary>The next given weekday in Kathmandu, at least two days ahead.</summary>
    private DateOnly NextWeekday(DayOfWeek weekday)
    {
        var day = DateOnly.FromDateTime(_factory.Clock.UtcNow.UtcDateTime.AddMinutes(345)).AddDays(2);
        while (day.DayOfWeek != weekday)
        {
            day = day.AddDays(1);
        }

        return day;
    }

    private async Task GoOnDutyAsync(TestAccount worker)
    {
        var current = await _client.SendAsync(worker, HttpMethod.Get, "/api/v1/provider/duty-status");
        var etag = current.Headers.ETag!.Tag.Trim('"');

        var changed = await _client.SendAsync(worker, HttpMethod.Put, "/api/v1/provider/duty-status",
            new { isOnDuty = true }, ifMatch: etag);

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
    }

    private async Task ApproveAsync(TestAccount reviewer, Guid applicationId)
    {
        var applicationUrl = $"/api/v1/admin/kyc-applications/{applicationId}";
        await _client.SendAsync(reviewer, HttpMethod.Post, $"{applicationUrl}/start-review", new { },
            idempotencyKey: true);
        var etag = (await _client.SendAsync(reviewer, HttpMethod.Get, applicationUrl)).Headers.ETag!.Tag.Trim('"');

        var approved = await _client.SendAsync(reviewer, HttpMethod.Post, $"{applicationUrl}/approve", new { },
            idempotencyKey: true, ifMatch: etag);

        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
    }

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
