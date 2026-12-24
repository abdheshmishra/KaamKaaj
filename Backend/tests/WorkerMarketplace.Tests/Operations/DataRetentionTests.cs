using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Customers;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;
using WorkerMarketplace.Infrastructure.Persistence;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Files;
using WorkerMarketplace.Tests.Identity;
using WorkerMarketplace.Tests.Providers;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Operations;

/// <summary>
/// The data-keeping job (D-130). Real SQL Server, rolled back; file bytes live in the test's own folder. Files that
/// were already in the database are marked deleted inside the test transaction first, so only this test's files count.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class DataRetentionTests : IDisposable
{
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public DataRetentionTests()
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
    public async Task Old_loose_upload_loses_its_bytes_but_new_attached_and_re_review_photos_stay()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var journey = new ProviderJourney(_factory, _client, world.Data);
        await HideEarlierFilesAsync();
        var oldLoose = await journey.UploadAsync(customer.Account, TestImages.JpegWithGps(), "ChatPhoto");
        var newLoose = await journey.UploadAsync(customer.Account, TestImages.JpegWithGps(), "ChatPhoto");
        var oldProfile = await journey.UploadAsync(customer.Account, TestImages.JpegWithGps(), "ProfilePhoto");
        var oldInDraft = await journey.UploadAsync(customer.Account, TestImages.JpegWithGps(), "ProfilePhoto");
        await AgeAsync([oldLoose, oldProfile, oldInDraft], 3);
        var profileId = await FileIdAsync(oldProfile);
        await _factory.WithDbAsync(async db =>
        {
            var profile = await db.Set<CustomerProfile>().FirstOrDefaultAsync(p => p.UserId == customer.Account.UserId);
            if (profile is null)
            {
                db.Set<CustomerProfile>().Add(new CustomerProfile { UserId = customer.Account.UserId, ProfilePhotoFileId = profileId });
            }
            else
            {
                profile.ProfilePhotoFileId = profileId;
            }

            await db.SaveChangesAsync();
        });
        await AddReReviewDraftAsync(customer.Account.UserId, await FileIdAsync(oldInDraft));
        var bytesBefore = Directory.GetFiles(_factory.FileRoot, "*", SearchOption.AllDirectories).Length;

        var run = await RunAsync(new RetentionOptions());

        Assert.Equal(1, run.UnattachedUploads);
        Assert.NotNull(await DeletedAtAsync(oldLoose));
        Assert.Null(await DeletedAtAsync(newLoose));
        Assert.Null(await DeletedAtAsync(oldProfile));
        Assert.Null(await DeletedAtAsync(oldInDraft));
        Assert.Equal(bytesBefore - 1, Directory.GetFiles(_factory.FileRoot, "*", SearchOption.AllDirectories).Length);
        var link = await _client.SendAsync(customer.Account, HttpMethod.Get, $"/api/v1/files/{oldLoose}/view-link");
        Assert.Equal(HttpStatusCode.NotFound, link.StatusCode);

        var again = await RunAsync(new RetentionOptions());
        Assert.Equal(0, again.UnattachedUploads); // a second run finds nothing more
    }

    [DatabaseFact]
    public async Task Saved_request_answers_go_a_week_after_they_expired()
    {
        var customer = await TestAccounts.CreateAsync(_factory, [Core.Identity.RoleId.Customer]);
        var now = _factory.Clock.UtcNow.UtcDateTime;
        await _factory.WithDbAsync(async db =>
        {
            db.Set<IdempotencyRecord>().AddRange(
                Record(customer.UserId, "retention-old", now.AddDays(-8)),
                Record(customer.UserId, "retention-recent", now.AddDays(-1)));
            await db.SaveChangesAsync();
        });

        var run = await RunAsync(new RetentionOptions());

        var left = await _factory.WithDbValueAsync(db => db.Set<IdempotencyRecord>().AsNoTracking()
            .Where(r => r.UserId == customer.UserId).Select(r => r.IdempotencyKey).ToListAsync());
        Assert.Equal(["retention-recent"], left);
        Assert.True(run.IdempotencyRecords >= 1);
    }

    [DatabaseFact]
    public async Task Rejected_application_documents_stay_until_the_owner_sets_a_period()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var journey = new ProviderJourney(_factory, _client, world.Data);
        await HideEarlierFilesAsync();
        var (applicant, applicationId) = await journey.SubmittedIndividualAsync();
        var decidedAt = _factory.Clock.UtcNow.UtcDateTime.AddDays(-40);
        await _factory.WithDbAsync(db => db.Set<ProviderApplication>().Where(a => a.PublicId == applicationId)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, ApplicationStatus.Rejected)
                .SetProperty(a => a.DecisionNote, "Documents were unreadable.")
                .SetProperty(a => a.ReviewedAt, decidedAt)));
        var documentFiles = await _factory.WithDbValueAsync(db => db.Set<KycDocument>().AsNoTracking()
            .Where(d => d.OwnerUserId == applicant.UserId).Select(d => d.FileId).ToListAsync());
        Assert.NotEmpty(documentFiles);

        var byDefault = await RunAsync(new RetentionOptions { UnattachedUploadDays = 0 });
        var tooSoon = await RunAsync(new RetentionOptions { UnattachedUploadDays = 0, RejectedApplicationDocumentDays = 60 });
        Assert.Equal(0, byDefault.RejectedDocuments);
        Assert.Equal(0, tooSoon.RejectedDocuments);

        var due = await RunAsync(new RetentionOptions { UnattachedUploadDays = 0, RejectedApplicationDocumentDays = 30 });

        Assert.Equal(documentFiles.Distinct().Count(), due.RejectedDocuments);
        var stillThere = await _factory.WithDbValueAsync(db => db.Set<StoredFile>().AsNoTracking()
            .CountAsync(f => documentFiles.Contains(f.Id) && f.DeletedAt == null));
        Assert.Equal(0, stillThere);
    }

    [DatabaseFact]
    public async Task Booking_photos_wait_for_the_period_and_for_open_cases()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var journey = new ProviderJourney(_factory, _client, world.Data);
        await HideEarlierFilesAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        Assert.Equal(HttpStatusCode.OK, (await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { })).StatusCode);
        var photo = await journey.UploadAsync(customer.Account, TestImages.JpegWithGps(), "ChatPhoto");
        var sent = await _client.SendAsync(customer.Account, HttpMethod.Post, Booking(bookingId) + "/messages",
            new { clientMessageId = Guid.NewGuid(), uploadId = photo });
        Assert.Equal(HttpStatusCode.Created, sent.StatusCode);
        var complaint = await _client.Post(customer.Account, "/api/v1/cases", new
        {
            type = "Complaint", bookingId, categoryCode = "other", description = "The worker came two hours late.",
        });
        Assert.Equal(HttpStatusCode.Created, complaint.StatusCode);
        var completedAt = _factory.Clock.UtcNow.UtcDateTime.AddDays(-40);
        await _factory.WithDbAsync(db => db.Set<Booking>().Where(b => b.PublicId == Guid.Parse(bookingId))
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.Status, BookingStatus.Completed)
                .SetProperty(b => b.CompletedAt, completedAt)));
        var keepOthers = new RetentionOptions { UnattachedUploadDays = 0, BookingPhotoDays = 30 };

        var byDefault = await RunAsync(new RetentionOptions { UnattachedUploadDays = 0 });
        var caseOpen = await RunAsync(keepOthers);
        Assert.Equal(0, byDefault.BookingPhotos);
        Assert.Equal(0, caseOpen.BookingPhotos);
        Assert.Null(await DeletedAtAsync(photo));

        var bookingDbId = await _factory.WithDbValueAsync(db => db.Set<Booking>().AsNoTracking()
            .Where(b => b.PublicId == Guid.Parse(bookingId)).Select(b => b.Id).SingleAsync());
        await _factory.WithDbAsync(db => db.Set<SupportCase>().Where(c => c.BookingId == bookingDbId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, CaseStatus.Resolved)));
        var caseClosed = await RunAsync(keepOthers);

        Assert.Equal(1, caseClosed.BookingPhotos);
        Assert.NotNull(await DeletedAtAsync(photo));
        var messages = await _client.Get(customer.Account, Booking(bookingId) + "/messages");
        Assert.Equal(HttpStatusCode.OK, messages.StatusCode); // the message itself stays
    }

    // ---------- helpers ----------

    private async Task<RetentionRun> RunAsync(RetentionOptions settings)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var job = new DataRetention(services.GetRequiredService<AppDbContext>(), services.GetRequiredService<IClock>(),
            services.GetRequiredService<IFileStorage>(), Options.Create(settings));
        return await job.RunAsync(default);
    }

    /// <summary>Files from earlier work in the development database are out of scope for this test.</summary>
    private Task HideEarlierFilesAsync()
    {
        var now = _factory.Clock.UtcNow.UtcDateTime;
        return _factory.WithDbAsync(db => db.Set<StoredFile>().Where(f => f.DeletedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(f => f.DeletedAt, now)));
    }

    private Task AgeAsync(IEnumerable<Guid> uploads, int days)
    {
        var ids = uploads.ToList();
        return _factory.WithDbAsync(db => db.Set<StoredFile>().Where(f => ids.Contains(f.PublicId))
            .ExecuteUpdateAsync(s => s.SetProperty(f => f.CreatedAt, f => f.CreatedAt.AddDays(-days))));
    }

    private Task<long> FileIdAsync(Guid upload) =>
        _factory.WithDbValueAsync(db => db.Set<StoredFile>().AsNoTracking()
            .Where(f => f.PublicId == upload).Select(f => f.Id).SingleAsync());

    private Task<DateTime?> DeletedAtAsync(Guid upload) =>
        _factory.WithDbValueAsync(db => db.Set<StoredFile>().AsNoTracking()
            .Where(f => f.PublicId == upload).Select(f => f.DeletedAt).SingleAsync());

    /// <summary>A re-review round keeps a new photo only in its saved changes until approval.</summary>
    private Task AddReReviewDraftAsync(long userId, long photoFileId) =>
        _factory.WithDbAsync(async db =>
        {
            db.Set<ProviderApplication>().Add(new ProviderApplication
            {
                Type = ApplicationType.Individual,
                ApplicantUserId = userId,
                Status = ApplicationStatus.Draft,
                DraftJson = "{\"personal\":{\"photoFileId\":" + photoFileId.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}}",
            });
            await db.SaveChangesAsync();
        });

    private static IdempotencyRecord Record(long userId, string key, DateTime expiresAt) => new()
    {
        UserId = userId,
        IdempotencyKey = key,
        Endpoint = "POST /api/v1/test",
        RequestHash = new byte[32],
        ResponseStatus = 200,
        ExpiresAt = expiresAt,
    };
}
