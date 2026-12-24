using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Communication;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Quotes.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Customers;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Quotes;

/// <summary>
/// The customer asks for prices: the request is sent to up to five providers who can do the job in that area.
/// The customer can cancel it while no booking has been made from it.
/// </summary>
public sealed class JobRequestService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    EligibleProviderFinder finder,
    FileService files,
    OutboxWriter outbox,
    IOptions<QuoteOptions> options,
    Operations.ProductEventRecorder events)
{
    /// <summary>POST /job-requests.</summary>
    public async Task<JobRequestCreated> CreateAsync(CreateJobRequestRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var customerId = currentUser.RequireUserId();
        await EnsureProfileFinishedAsync(customerId, ct).ConfigureAwait(false);
        var service = await QuotableServiceAsync(input.ServiceId!.Value, ct).ConfigureAwait(false);
        var address = await db.Set<Address>().AsNoTracking()
                          .FirstOrDefaultAsync(a => a.PublicId == input.AddressId && a.UserId == customerId
                                                                                  && !a.IsDeleted, ct)
                          .ConfigureAwait(false)
                      ?? throw AppException.NotFound();
        var wardEnabled = await db.Set<Ward>().AnyAsync(w => w.Id == address.WardId && w.IsEnabled, ct)
            .ConfigureAwait(false);
        if (!wardEnabled)
        {
            throw BookingErrors.AreaNotServedNow();
        }

        var now = clock.UtcNow.UtcDateTime;
        var preferredFrom = input.PreferredFromUtc!.Value.ToUniversalTime();
        var preferredTo = input.PreferredToUtc!.Value.ToUniversalTime();
        if (preferredFrom <= now)
        {
            throw FieldErrors.Invalid("preferredFromUtc", "IN_THE_PAST", "Please choose dates in the future.");
        }

        var invited = await InviteesAsync(service, address.WardId, preferredFrom, preferredTo, ct)
            .ConfigureAwait(false);
        var request = new JobRequest
        {
            CustomerUserId = customerId,
            ServiceId = service.Id,
            CategoryId = service.CategoryId,
            Description = input.Description!.Trim(),
            AddressId = address.Id,
            WardId = address.WardId,
            PreferredFrom = preferredFrom,
            PreferredTo = preferredTo,
            PreferredTimeOfDay = input.PreferredTimeOfDay is null
                ? PreferredTimeOfDay.Any
                : Enum.Parse<PreferredTimeOfDay>(input.PreferredTimeOfDay),
            BudgetMin = input.BudgetMin,
            BudgetMax = input.BudgetMax,
            ExpiresAt = now.AddDays(options.Value.JobRequestExpiryDays),
        };

        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            var photos = await ClaimPhotosAsync(input.UploadIds ?? [], customerId, attemptToken)
                .ConfigureAwait(false);
            db.Set<JobRequest>().Add(request);
            events.Add("quote-request-submitted", new { invited = invited.Count });
            await db.SaveChangesAsync(attemptToken).ConfigureAwait(false);

            foreach (var providerId in invited)
            {
                db.Set<JobRequestRecipient>().Add(new JobRequestRecipient
                {
                    JobRequestId = request.Id, ProviderId = providerId, NotifiedAt = now,
                });
            }

            foreach (var photo in photos)
            {
                db.Set<BookingFile>().Add(new BookingFile
                {
                    JobRequestId = request.Id, FileId = photo.Id, Kind = BookingFileKind.CustomerIssuePhoto,
                    UploadedByUserId = customerId,
                });
            }

            outbox.Add("job-request.new", new { jobRequestId = request.PublicId, invitedCount = invited.Count },
                "job-request.new:" + request.PublicId);
            await db.SaveChangesAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        return new JobRequestCreated(request.PublicId, request.Status, request.ExpiresAt, invited.Count);
    }

    /// <summary>
    /// POST /job-requests/{id}/cancel: only while no booking has been made from it. Every answer still waiting is
    /// closed as not selected.
    /// </summary>
    public async Task<JobRequestCancelled> CancelAsync(Guid jobRequestId, CancelJobRequestRequest input,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var customerId = currentUser.RequireUserId();
        var request = await db.Set<JobRequest>()
                          .FirstOrDefaultAsync(r => r.PublicId == jobRequestId && r.CustomerUserId == customerId, ct)
                          .ConfigureAwait(false)
                      ?? throw AppException.NotFound();
        if (request.Status is not (JobRequestStatus.Open or JobRequestStatus.QuotesReceived))
        {
            throw QuoteErrors.Closed(request.Status);
        }

        request.Status = JobRequestStatus.Cancelled;
        await CloseAnswersAsync(request.Id, ct).ConfigureAwait(false);
        outbox.Add("job-request.cancelled", new { jobRequestId = request.PublicId },
            "job-request.cancelled:" + request.PublicId);
        await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);
        return new JobRequestCancelled(request.PublicId, request.Status, []);
    }

    /// <summary>Prices and inspection offers still waiting for the customer become "not selected".</summary>
    private async Task CloseAnswersAsync(long jobRequestId, CancellationToken ct)
    {
        var waiting = await (from version in db.Set<QuoteVersion>()
                             join quote in db.Set<Quote>() on version.QuoteId equals quote.Id
                             where quote.JobRequestId == jobRequestId
                                   && version.Status == QuoteVersionStatus.Submitted
                             select version)
            .ToListAsync(ct).ConfigureAwait(false);
        waiting.ForEach(v => v.Status = QuoteVersionStatus.NotSelected);
        var offers = await db.Set<InspectionOffer>()
            .Where(o => o.JobRequestId == jobRequestId && o.Status == InspectionOfferStatus.Offered)
            .ToListAsync(ct).ConfigureAwait(false);
        offers.ForEach(o => o.Status = InspectionOfferStatus.NotSelected);
    }

    /// <summary>
    /// Up to the set number of providers who can do the job in the ward (same rules as search, but no fixed rate is
    /// needed): best rated and most experienced first.
    /// </summary>
    private async Task<List<long>> InviteesAsync(Service service, int wardId, DateTime fromUtc, DateTime toUtc,
        CancellationToken ct)
    {
        var calendars = await finder.FindAsync(service, wardId, SlotGrid.NepalDateOf(fromUtc),
            SlotGrid.NepalDateOf(toUtc), onlyProviderId: null, ct, forQuotes: true).ConfigureAwait(false);
        return calendars
            .Select(c => c.Provider)
            .OrderByDescending(p => p.RatingAverage ?? 0)
            .ThenByDescending(p => p.CompletedJobCount)
            .ThenBy(p => p.Id)
            .Take(options.Value.MaxRecipients)
            .Select(p => p.Id)
            .ToList();
    }

    /// <summary>An active service in an active category that can be priced by quotes.</summary>
    private async Task<Service> QuotableServiceAsync(Guid serviceId, CancellationToken ct)
    {
        var found = await (from service in db.Set<Service>().AsNoTracking()
                           join category in db.Set<ServiceCategory>().AsNoTracking()
                               on service.CategoryId equals category.Id
                           where service.PublicId == serviceId
                           select new { service, CategoryActive = category.IsActive })
                        .FirstOrDefaultAsync(ct).ConfigureAwait(false)
                    ?? throw AppException.NotFound();
        if (!found.service.IsActive || !found.CategoryActive)
        {
            throw BookingErrors.NotBookable();
        }

        if (found.service.BookingMode == BookingMode.FixedPrice)
        {
            throw BookingErrors.NotBookable("This service is booked at a fixed price, not by asking for quotes.");
        }

        return found.service;
    }

    private async Task EnsureProfileFinishedAsync(long customerId, CancellationToken ct)
    {
        var status = await db.Set<User>().Where(u => u.Id == customerId).Select(u => u.Status)
            .FirstAsync(ct).ConfigureAwait(false);
        if (status == UserStatus.PendingProfile)
        {
            throw BookingErrors.ProfileNotFinished();
        }
    }

    /// <summary>The customer's own recent photo uploads, each used once only.</summary>
    private async Task<List<StoredFile>> ClaimPhotosAsync(IReadOnlyList<Guid> uploadIds, long customerId,
        CancellationToken ct)
    {
        var photos = new List<StoredFile>();
        foreach (var uploadId in uploadIds)
        {
            var photo = await files.ClaimUploadAsync(uploadId, FilePurpose.BookingPhoto, customerId, null,
                "uploadIds", ct).ConfigureAwait(false);
            var alreadyUsed = await db.Set<BookingFile>().AnyAsync(f => f.FileId == photo.Id, ct)
                .ConfigureAwait(false);
            if (alreadyUsed)
            {
                throw FieldErrors.Invalid("uploadIds", "FILE_ALREADY_USED",
                    "That photo is already on another booking or request.");
            }

            photos.Add(photo);
        }

        return photos;
    }
}
