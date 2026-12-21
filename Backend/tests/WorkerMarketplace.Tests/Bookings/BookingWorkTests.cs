using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Files;
using WorkerMarketplace.Tests.Identity;
using WorkerMarketplace.Tests.Providers;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Bookings;

/// <summary>
/// Doing the job: travel, the arrival code, starting, handing in the work and finishing with the completion code or
/// the customer's confirmation. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class BookingWorkTests : IDisposable
{
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public BookingWorkTests()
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
    public async Task A_worker_does_the_whole_job_with_the_customers_two_codes()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await AcceptedJobAsync(world, customer, worker);
        var photo = await new ProviderJourney(_factory, _client, world.Data)
            .UploadAsync(worker.Account, TestImages.JpegWithGps(), "WorkEvidence");

        var travelling = await Json(await Step(worker.Account, bookingId, "start-travel"));
        var arrivalAnswer = await _client.Get(customer.Account, Booking(bookingId) + "/otp/arrival");
        var customerView = await Json(await _client.Get(customer.Account, Booking(bookingId)));
        var arrived = await Json(await Step(worker.Account, bookingId, "verify-arrival",
            new { code = (await Json(arrivalAnswer)).GetProperty("code").GetString() }));
        var working = await Json(await Step(worker.Account, bookingId, "start-work"));
        var submitted = await Json(await Step(worker.Account, bookingId, "submit-work",
            new { photoUploadIds = new[] { photo }, notes = "Replaced the washer and tested it." }));
        var toCheck = await Json(await _client.Get(customer.Account, Booking(bookingId)));
        var completionCode = await CodeAsync(customer, bookingId, "completion");
        var completed = await Json(await Step(worker.Account, bookingId, "verify-completion",
            new { code = completionCode }));

        Assert.Equal("WorkerEnRoute", travelling.GetProperty("status").GetString());
        Assert.Equal(["verify-arrival", "cancel"], Strings(travelling.GetProperty("allowedActions")));
        Assert.Equal("no-store", arrivalAnswer.Headers.CacheControl?.ToString());
        Assert.Equal(["show-arrival-code", "cancel"], Strings(customerView.GetProperty("allowedActions")));
        Assert.Equal("Arrived", arrived.GetProperty("status").GetString());
        Assert.Equal(["start-work", "cancel"], Strings(arrived.GetProperty("allowedActions")));
        Assert.Equal("InProgress", working.GetProperty("status").GetString());
        Assert.Equal("WorkSubmitted", submitted.GetProperty("status").GetString());
        // C-18: the customer checks the work with the provider's notes and the hand-in time in front of them.
        Assert.Equal("Replaced the washer and tested it.", toCheck.GetProperty("workNotes").GetString());
        Assert.NotEqual(JsonValueKind.Null, toCheck.GetProperty("workSubmittedAtUtc").ValueKind);
        Assert.Equal(JsonValueKind.Null, customerView.GetProperty("workNotes").ValueKind);
        Assert.Equal("Completed", completed.GetProperty("status").GetString());
        Assert.Equal(["report-problem"], Strings(completed.GetProperty("allowedActions")));

        var booking = await StoredAsync(bookingId);
        Assert.Equal(CompletionMethod.CustomerCodeViaProvider, booking.CompletionMethod);
        Assert.Equal(600m, booking.FinalAmount);
        Assert.NotNull(booking.ArrivedAt);
        Assert.NotNull(booking.WorkSubmittedAt);
        var facts = await _factory.WithDbValueAsync(async db => new
        {
            Evidence = await db.Set<BookingFile>()
                .CountAsync(f => f.BookingId == booking.Id && f.Kind == BookingFileKind.WorkEvidence),
            Jobs = await db.Set<Provider>().Where(p => p.Id == booking.ProviderId).Select(p => p.CompletedJobCount)
                .SingleAsync(),
            Finished = await db.Set<BookingAssignment>()
                .CountAsync(a => a.BookingId == booking.Id && !a.IsActive
                                 && a.EndReason == AssignmentEndReason.Completed),
            Note = await db.Set<BookingStatusChange>()
                .Where(h => h.BookingId == booking.Id && h.Action == "submit-work").Select(h => h.Note).SingleAsync(),
        });
        Assert.Equal(1, facts.Evidence);
        Assert.Equal(1, facts.Jobs);
        Assert.Equal(1, facts.Finished);
        Assert.Equal("Replaced the washer and tested it.", facts.Note);
    }

    [DatabaseFact]
    public async Task Five_wrong_arrival_codes_lock_it_until_the_customer_gets_a_new_one()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await AcceptedJobAsync(world, customer, worker);
        await Step(worker.Account, bookingId, "start-travel");
        var rightCode = await CodeAsync(customer, bookingId, "arrival");
        var wrongCode = rightCode == "000000" ? "111111" : "000000";

        var answers = new List<HttpResponseMessage>();
        for (var i = 0; i < 5; i++)
        {
            answers.Add(await Step(worker.Account, bookingId, "verify-arrival", new { code = wrongCode }));
        }

        var rightButLocked = await Step(worker.Account, bookingId, "verify-arrival", new { code = rightCode });
        var shown = await Json(await _client.Get(customer.Account, Booking(bookingId) + "/otp/arrival"));
        var renewed = await _client.Post(customer.Account, Booking(bookingId) + "/otp/arrival/regenerate", new { });
        var newCode = (await Json(renewed)).GetProperty("code").GetString();
        var arrived = await Step(worker.Account, bookingId, "verify-arrival", new { code = newCode });

        var first = await Json(answers[0]);
        Assert.Equal("OTP_INVALID", first.GetProperty("code").GetString());
        Assert.Equal(4, first.GetProperty("attemptsLeft").GetInt32());
        Assert.Equal("OTP_ATTEMPTS_EXCEEDED", await Code(answers[4]));
        Assert.Equal("OTP_ATTEMPTS_EXCEEDED", await Code(rightButLocked));
        Assert.Equal("Locked", shown.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, shown.GetProperty("code").ValueKind);
        Assert.Equal(HttpStatusCode.Created, renewed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, arrived.StatusCode);
    }

    [DatabaseFact]
    public async Task An_expired_code_is_refused_and_an_arrival_code_never_finishes_the_job()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await AcceptedJobAsync(world, customer, worker);
        await Step(worker.Account, bookingId, "start-travel");
        var firstCode = await CodeAsync(customer, bookingId, "arrival");

        _factory.Clock.Advance(TimeSpan.FromSeconds(301));
        var late = await Step(worker.Account, bookingId, "verify-arrival", new { code = firstCode });
        var shown = await Json(await _client.Get(customer.Account, Booking(bookingId) + "/otp/arrival"));
        await _client.Post(customer.Account, Booking(bookingId) + "/otp/arrival/regenerate", new { });
        var arrivalCode = await CodeAsync(customer, bookingId, "arrival");
        await Step(worker.Account, bookingId, "verify-arrival", new { code = arrivalCode });
        await Step(worker.Account, bookingId, "start-work");
        await Step(worker.Account, bookingId, "submit-work", new { notes = "Fixed the leaking tap." });
        var completionCode = await CodeAsync(customer, bookingId, "completion");
        var wrongPurpose = arrivalCode == completionCode
            ? null
            : await Step(worker.Account, bookingId, "verify-completion", new { code = arrivalCode });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, late.StatusCode);
        Assert.Equal("OTP_EXPIRED", await Code(late));
        Assert.Equal("Expired", shown.GetProperty("state").GetString());
        if (wrongPurpose is not null)
        {
            Assert.Equal("OTP_INVALID", await Code(wrongPurpose));
        }
    }

    [DatabaseFact]
    public async Task The_customer_can_confirm_in_the_app_and_the_code_then_stops_working()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await AcceptedJobAsync(world, customer, worker);
        await WorkUntilSubmittedAsync(customer, worker.Account, bookingId);
        var completionCode = await CodeAsync(customer, bookingId, "completion");

        var withCash = await _client.Post(customer.Account, Booking(bookingId) + "/confirm-completion",
            new { cashAmountConfirmed = 600 });
        var byWorker = await _client.Post(worker.Account, Booking(bookingId) + "/confirm-completion", new { });
        var confirmed = await _client.Post(customer.Account, Booking(bookingId) + "/confirm-completion", new { });
        var codeAfter = await Step(worker.Account, bookingId, "verify-completion", new { code = completionCode });
        var showAfter = await _client.Get(customer.Account, Booking(bookingId) + "/otp/completion");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, withCash.StatusCode);
        Assert.Equal("NOT_ALLOWED", await FieldCode(withCash, "cashAmountConfirmed"));
        Assert.Equal(HttpStatusCode.Forbidden, byWorker.StatusCode);
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        Assert.Equal("Completed", (await Json(confirmed)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, codeAfter.StatusCode);
        Assert.Equal("INVALID_STATE_TRANSITION", await Code(codeAfter));
        Assert.Equal("OTP_NOT_AVAILABLE", await Code(showAfter));
        Assert.Equal(CompletionMethod.CustomerApp, (await StoredAsync(bookingId)).CompletionMethod);
    }

    [DatabaseFact]
    public async Task Steps_cant_be_skipped_and_each_side_keeps_to_its_own_buttons()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await AcceptedJobAsync(world, customer, worker);

        var skipToWork = await Step(worker.Account, bookingId, "start-work");
        var customerTravels = await Step(customer.Account, bookingId, "start-travel");
        var noCodeYet = await _client.Get(customer.Account, Booking(bookingId) + "/otp/arrival");
        var wrongPurpose = await _client.Get(customer.Account, Booking(bookingId) + "/otp/payment");
        await Step(worker.Account, bookingId, "start-travel");
        await Step(worker.Account, bookingId, "verify-arrival",
            new { code = await CodeAsync(customer, bookingId, "arrival") });
        await Step(worker.Account, bookingId, "start-work");
        var noEvidence = await Step(worker.Account, bookingId, "submit-work", new { notes = "Done." });

        Assert.Equal(HttpStatusCode.Conflict, skipToWork.StatusCode);
        var conflict = await Json(skipToWork);
        Assert.Equal("Accepted", conflict.GetProperty("currentStatus").GetString());
        Assert.Equal(["start-travel", "cancel"], Strings(conflict.GetProperty("allowedActions")));
        Assert.Equal(HttpStatusCode.Forbidden, customerTravels.StatusCode);
        Assert.Equal("OTP_NOT_AVAILABLE", await Code(noCodeYet));
        Assert.Equal(HttpStatusCode.NotFound, wrongPurpose.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, noEvidence.StatusCode);
        Assert.Equal("EVIDENCE_REQUIRED", await FieldCode(noEvidence, "notes"));
    }

    [DatabaseFact]
    public async Task Handed_in_work_cant_be_cancelled_and_a_completed_job_cant_be_changed()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await AcceptedJobAsync(world, customer, worker);
        await WorkUntilSubmittedAsync(customer, worker.Account, bookingId);

        var cancelHandedIn = await _client.Post(customer.Account, Booking(bookingId) + "/cancel",
            new { reasonCode = "changed-my-mind", expectedFee = 0 });
        var workerConfirms = await _client.Post(worker.Account, Booking(bookingId) + "/confirm-completion", new { });
        await _client.Post(customer.Account, Booking(bookingId) + "/confirm-completion", new { });
        var afterCompletion = new[]
        {
            await Step(worker.Account, bookingId, "start-travel"),
            await Step(worker.Account, bookingId, "start-work"),
            await Step(worker.Account, bookingId, "submit-work", new { notes = "Fixed the leaking tap again." }),
            await _client.Post(customer.Account, Booking(bookingId) + "/confirm-completion", new { }),
            await _client.Post(customer.Account, Booking(bookingId) + "/cancel",
                new { reasonCode = "changed-my-mind", expectedFee = 0 }),
            await _client.Post(worker.Account, Booking(bookingId) + "/cancel", new { reasonCode = "transport-problem" }),
        };

        Assert.Equal("INVALID_STATE_TRANSITION", await Code(cancelHandedIn));
        Assert.Equal(HttpStatusCode.Forbidden, workerConfirms.StatusCode);
        Assert.All(afterCompletion, response => Assert.Equal(HttpStatusCode.Conflict, response.StatusCode));
        Assert.Equal(BookingStatus.Completed, (await StoredAsync(bookingId)).Status);
    }

    [DatabaseFact]
    public async Task In_a_company_only_the_assigned_member_does_the_job()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var company = await world.CompanyAsync(freeMembers: 0);
        var bikash = await world.MemberAsync(company, "Bikash Rai");
        var sunil = await world.MemberAsync(company, "Sunil Gurung");
        await world.MakeAdminAWorkerAsync(company);
        var bookingId = await _client.BookAsync(customer,
            world.Request(customer, company, await world.TomorrowAsync(), expectedTotal: 700));
        await _client.Post(company.Account, Booking(bookingId) + "/accept", new { });

        var beforeAssigning = await Step(company.Account, bookingId, "start-travel");
        await _client.Post(company.Account, Booking(bookingId) + "/assign", new { memberUserId = bikash.PublicId });
        var adminTravels = await Step(company.Account, bookingId, "start-travel");
        var otherMember = await Step(sunil, bookingId, "start-travel");
        var bikashDetail = await Json(await _client.Get(bikash, $"{ProviderJobs}/{bookingId}"));
        var bikashTravels = await Step(bikash, bookingId, "start-travel");
        var reassignLate = await _client.Post(company.Account, Booking(bookingId) + "/reassign",
            new { memberUserId = sunil.PublicId });

        Assert.Equal("MEMBER_NOT_ASSIGNED", await Code(beforeAssigning));
        Assert.Equal(HttpStatusCode.Forbidden, adminTravels.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherMember.StatusCode);
        Assert.Equal(["start-travel"], Strings(bikashDetail.GetProperty("allowedActions")));
        Assert.Equal(HttpStatusCode.OK, bikashTravels.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, reassignLate.StatusCode);
    }

    private Task<HttpResponseMessage> Step(TestAccount account, string bookingId, string action, object? body = null) =>
        _client.Post(account, $"{Booking(bookingId)}/{action}", body ?? new { });

    private async Task<string> CodeAsync(TestCustomer customer, string bookingId, string purpose)
    {
        var view = await Json(await _client.Get(customer.Account, $"{Booking(bookingId)}/otp/{purpose}"));
        return view.GetProperty("code").GetString() ?? throw new InvalidOperationException("No code: " + view);
    }

    private async Task<string> AcceptedJobAsync(BookingTestWorld world, TestCustomer customer, TestProvider worker)
    {
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        var accepted = await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        return bookingId;
    }

    private async Task WorkUntilSubmittedAsync(TestCustomer customer, TestAccount worker, string bookingId)
    {
        await Step(worker, bookingId, "start-travel");
        await Step(worker, bookingId, "verify-arrival", new { code = await CodeAsync(customer, bookingId, "arrival") });
        await Step(worker, bookingId, "start-work");
        var submitted = await Step(worker, bookingId, "submit-work", new { notes = "Fixed the leaking tap." });
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
    }

    private Task<Booking> StoredAsync(string bookingId) =>
        _factory.WithDbValueAsync(db => db.Set<Booking>().AsNoTracking()
            .SingleAsync(b => b.PublicId == Guid.Parse(bookingId)));
}
