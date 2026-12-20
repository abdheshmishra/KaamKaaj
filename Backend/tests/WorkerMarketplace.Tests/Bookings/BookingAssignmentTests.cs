using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Discovery;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Bookings;

/// <summary>
/// Company admins picking and changing the member who does a job, the start-time timer for jobs with no member,
/// the double-booking guards and booked times leaving search. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class BookingAssignmentTests : IDisposable
{
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public BookingAssignmentTests()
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
    public async Task The_admin_assigns_a_member_who_then_sees_the_job_and_the_customer_sees_them()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var company = await world.CompanyAsync(freeMembers: 0);
        var bikash = await world.MemberAsync(company, "Bikash Rai");
        var bookingId = await AcceptedCompanyJobAsync(world, customer, company);

        var needsAction = await Json(await _client.Get(company.Account, CompanyJobs + "?view=needs-action"));
        var assigned = await _client.Post(company.Account, Booking(bookingId) + "/assign",
            new { memberUserId = bikash.PublicId });
        var memberList = await Json(await _client.Get(bikash, ProviderJobs + "?view=upcoming"));
        var memberDetail = await Json(await _client.Get(bikash, $"{ProviderJobs}/{bookingId}"));
        var memberTimeline = await _client.Get(bikash, Booking(bookingId) + "/timeline");
        var customerDetail = await Json(await _client.Get(customer.Account, Booking(bookingId)));

        Assert.Equal(["assign", "cancel"], Strings(Assert.Single(needsAction.GetProperty("items").EnumerateArray())
            .GetProperty("allowedActions")));
        Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
        var summary = await Json(assigned);
        Assert.Equal("Accepted", summary.GetProperty("status").GetString());
        Assert.Equal("Bikash", summary.GetProperty("member").GetProperty("firstName").GetString());
        Assert.False(summary.GetProperty("assignmentOverdue").GetBoolean());
        Assert.Equal(["reassign", "cancel"], Strings(summary.GetProperty("allowedActions")));
        Assert.Single(memberList.GetProperty("items").EnumerateArray());
        Assert.NotEqual(JsonValueKind.Null, memberDetail.GetProperty("address").GetProperty("text").ValueKind);
        var memberPrice = memberDetail.GetProperty("priceSummary");
        Assert.Equal(JsonValueKind.Null, memberPrice.GetProperty("commissionPercent").ValueKind);
        Assert.Equal(HttpStatusCode.OK, memberTimeline.StatusCode);
        Assert.Equal("Bikash", customerDetail.GetProperty("member").GetProperty("firstName").GetString());
        var contact = customerDetail.GetProperty("contact");
        Assert.StartsWith("+977", contact.GetProperty("memberPhone").GetString());
        Assert.Equal("+9779801111111", contact.GetProperty("companyPhone").GetString());
    }

    [DatabaseFact]
    public async Task Members_who_cant_take_the_job_are_refused_with_the_reason()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var company = await world.CompanyAsync(freeMembers: 0);
        var bikash = await world.MemberAsync(company, "Bikash Rai");
        var resting = await world.MemberAsync(company, "Sunil Gurung");
        var otherCompany = await world.CompanyAsync(freeMembers: 0);
        var outsider = await world.MemberAsync(otherCompany, "Kiran Lama");
        var bookingId = await AcceptedCompanyJobAsync(world, customer, company);
        await world.ChangeMemberAsync(resting, member => member.IsOnDuty = false);

        var offDuty = await Assign(company, bookingId, resting);
        var notOurs = await Assign(company, bookingId, outsider);
        var first = await Assign(company, bookingId, bikash);
        var second = await Assign(company, bookingId, bikash);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, offDuty.StatusCode);
        var refusal = await Json(offDuty);
        Assert.Equal("MEMBER_NOT_ELIGIBLE", refusal.GetProperty("code").GetString());
        Assert.Equal("OFF_DUTY", refusal.GetProperty("reason").GetString());
        Assert.Equal(HttpStatusCode.NotFound, notOurs.StatusCode);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("ALREADY_ASSIGNED", await Code(second));
    }

    [DatabaseFact]
    public async Task A_member_cant_be_given_two_jobs_at_the_same_time()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var sita = await world.CustomerAsync();
        var gita = await world.CustomerAsync("Gita Karki");
        var company = await world.CompanyAsync(freeMembers: 0);
        var bikash = await world.MemberAsync(company, "Bikash Rai");
        await world.MemberAsync(company, "Sunil Gurung");
        var firstJob = await AcceptedCompanyJobAsync(world, sita, company);
        var secondJob = await AcceptedCompanyJobAsync(world, gita, company);

        var first = await Assign(company, firstJob, bikash);
        var clash = await Assign(company, secondJob, bikash);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, clash.StatusCode);
        Assert.Equal("SLOT_TAKEN", await Code(clash));
    }

    [DatabaseFact]
    public async Task Reassigning_moves_the_job_and_the_first_member_loses_sight_of_it()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var company = await world.CompanyAsync(freeMembers: 0);
        var bikash = await world.MemberAsync(company, "Bikash Rai");
        var sunil = await world.MemberAsync(company, "Sunil Gurung");
        var bookingId = await AcceptedCompanyJobAsync(world, customer, company);
        await Assign(company, bookingId, bikash);

        var moved = await _client.Post(company.Account, Booking(bookingId) + "/reassign",
            new { memberUserId = sunil.PublicId, note = "Bikash is unwell" });
        var sameAgain = await _client.Post(company.Account, Booking(bookingId) + "/reassign",
            new { memberUserId = sunil.PublicId });
        var bikashDetail = await _client.Get(bikash, $"{ProviderJobs}/{bookingId}");
        var bikashList = await Json(await _client.Get(bikash, ProviderJobs + "?view=upcoming"));
        var sunilDetail = await _client.Get(sunil, $"{ProviderJobs}/{bookingId}");
        var timeline = await Json(await _client.Get(company.Account, Booking(bookingId) + "/timeline"));

        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        var summary = await Json(moved);
        Assert.Equal("Accepted", summary.GetProperty("status").GetString());
        Assert.Equal("Sunil", summary.GetProperty("member").GetProperty("firstName").GetString());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, sameAgain.StatusCode);
        Assert.Equal("SAME_MEMBER", await FieldCode(sameAgain, "memberUserId"));
        Assert.Equal(HttpStatusCode.NotFound, bikashDetail.StatusCode);
        Assert.Empty(bikashList.GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.OK, sunilDetail.StatusCode);
        Assert.Contains(timeline.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("action").GetString() == "reassign");
        var ended = await _factory.WithDbValueAsync(db => db.Set<BookingAssignment>()
            .CountAsync(a => a.MemberUserId == bikash.UserId && !a.IsActive
                             && a.EndReason == AssignmentEndReason.Reassigned));
        Assert.Equal(1, ended);
    }

    [DatabaseFact]
    public async Task The_admin_is_reminded_once_and_a_job_with_no_member_is_cancelled_at_the_start_time()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var company = await world.CompanyAsync(freeMembers: 1);
        var slot = await world.TomorrowAsync();
        var bookingId = await AcceptedCompanyJobAsync(world, customer, company, slot);

        // Past the "assign by" time (two hours before the start), the admin is reminded once.
        _factory.Clock.Advance(slot.Start.AddMinutes(-119) - _factory.Clock.UtcNow.UtcDateTime);
        var firstRound = await RunTimersAsync(timers => timers.RemindOverdueAssignmentsAsync(default));
        var secondRound = await RunTimersAsync(timers => timers.RemindOverdueAssignmentsAsync(default));
        var overdue = await Json(await _client.Get(company.Account, CompanyJobs + "?view=needs-action"));

        // At the start time the job is cancelled.
        _factory.Clock.Advance(TimeSpan.FromMinutes(120));
        var cancelled = await RunTimersAsync(timers => timers.CancelUnassignedJobsAsync(default));

        Assert.Equal(1, firstRound);
        Assert.Equal(0, secondRound);
        Assert.Equal("assignment-overdue",
            Assert.Single(overdue.GetProperty("items").EnumerateArray()).GetProperty("needsAction").GetString());
        Assert.Equal(1, cancelled);
        var booking = await _factory.WithDbValueAsync(db => db.Set<Booking>()
            .SingleAsync(b => b.PublicId == Guid.Parse(bookingId)));
        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        Assert.Equal(ActorRoles.Provider, booking.CancelledByRole);
        Assert.Equal(BookingTimers.UnassignedPolicy, booking.CancelPolicyCode);
    }

    [DatabaseFact]
    public async Task Booked_times_are_left_out_of_search()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var slot = await world.TomorrowAsync();
        var searchUrl = "/api/v1/providers/search"
                        + $"?serviceId={world.Data.FixedService}&wardId={world.Data.EnabledWard}"
                        + $"&slotStartUtc={SearchTestWorld.Iso(slot.Start)}&slotEndUtc={SearchTestWorld.Iso(slot.End)}";

        var before = await Json(await _client.GetAsync(searchUrl));
        await _client.BookAsync(customer, world.Request(customer, worker, slot));
        var after = await Json(await _client.GetAsync(searchUrl));

        Assert.Equal(1, before.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, after.GetProperty("totalCount").GetInt32());
    }

    [DatabaseFact]
    public async Task The_database_refuses_a_second_job_for_a_worker_at_the_same_start_time()
    {
        // Two accepts racing past the application checks would both try to save an assignment like this.
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var morning = await world.TomorrowAsync();
        var firstJob = await _client.BookAsync(customer, world.Request(customer, worker, morning));
        await _client.Post(worker.Account, Booking(firstJob) + "/accept", new { });
        var afternoon = await world.TomorrowAsync("14:00");
        var secondJob = await _client.BookAsync(customer, world.Request(customer, worker, afternoon));

        var error = await Record.ExceptionAsync(() => _factory.WithDbAsync(async db =>
        {
            var booking = await db.Set<Booking>().SingleAsync(b => b.PublicId == Guid.Parse(secondJob));
            db.Add(new BookingAssignment
            {
                BookingId = booking.Id, ProviderId = booking.ProviderId, ProviderType = ProviderType.Individual,
                SlotStart = morning.Start, SlotEnd = morning.End, AssignedByUserId = worker.Account.UserId,
                AssignedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }));

        Assert.IsType<DbUpdateException>(error);
        Assert.Contains("UX_BookingAssignments_Individual_SlotStart", error.InnerException?.Message,
            StringComparison.Ordinal);
    }

    [DatabaseFact]
    public async Task The_team_list_counts_jobs_and_a_member_with_jobs_cant_be_removed_and_the_admin_sees_the_job()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var company = await world.CompanyAsync(freeMembers: 0);
        var bikash = await world.MemberAsync(company, "Bikash Rai");
        var bookingId = await AcceptedCompanyJobAsync(world, customer, company);
        Assert.Equal(HttpStatusCode.OK, (await Assign(company, bookingId, bikash)).StatusCode);

        var team = await Json(await _client.Get(company.Account, "/api/v1/company/members"));
        var row = team.GetProperty("members").EnumerateArray()
            .Single(m => m.GetProperty("userId").GetString() == bikash.PublicId.ToString());
        var removed = await _client.Post(company.Account,
            $"/api/v1/company/members/{row.GetProperty("memberId").GetString()}/deactivate", new { reason = "Left" });
        // The admin does no jobs: the worker's job page is closed to them, the company's one is open.
        var asWorker = await _client.Get(company.Account, $"{ProviderJobs}/{bookingId}");
        var asAdmin = await _client.Get(company.Account, $"{CompanyJobs}/{bookingId}");
        var otherCompany = await world.CompanyAsync(freeMembers: 0);
        var asOtherAdmin = await _client.Get(otherCompany.Account, $"{CompanyJobs}/{bookingId}");

        Assert.Equal(1, row.GetProperty("upcomingJobCount").GetInt32());
        Assert.Equal(0, row.GetProperty("completedJobCount").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, removed.StatusCode);
        var problem = await Json(removed);
        Assert.Equal("MEMBER_HAS_JOBS", problem.GetProperty("code").GetString());
        Assert.Equal(bookingId, Assert.Single(problem.GetProperty("jobs").EnumerateArray()).GetProperty("publicId").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, asWorker.StatusCode);
        Assert.Equal(HttpStatusCode.OK, asAdmin.StatusCode);
        var detail = await Json(asAdmin);
        Assert.Equal("Bikash", detail.GetProperty("member").GetProperty("firstName").GetString());
        Assert.Equal(["reassign", "cancel"], Strings(detail.GetProperty("allowedActions")));
        Assert.Equal(HttpStatusCode.NotFound, asOtherAdmin.StatusCode);
    }

    private Task<HttpResponseMessage> Assign(TestProvider company, string bookingId, TestAccount member) =>
        _client.Post(company.Account, Booking(bookingId) + "/assign", new { memberUserId = member.PublicId });

    /// <summary>A booking the company has accepted, waiting for a member (tomorrow 10:00 unless given).</summary>
    private async Task<string> AcceptedCompanyJobAsync(BookingTestWorld world, TestCustomer customer,
        TestProvider company, (DateTime Start, DateTime End)? slot = null)
    {
        var bookingId = await _client.BookAsync(customer,
            world.Request(customer, company, slot ?? await world.TomorrowAsync(), expectedTotal: 700));
        var accepted = await _client.Post(company.Account, Booking(bookingId) + "/accept", new { });
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        return bookingId;
    }

    private async Task<int> RunTimersAsync(Func<BookingTimers, Task<int>> run)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await run(scope.ServiceProvider.GetRequiredService<BookingTimers>());
    }
}
