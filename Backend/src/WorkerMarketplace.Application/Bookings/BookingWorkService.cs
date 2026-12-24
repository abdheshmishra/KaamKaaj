using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Communication;
using WorkerMarketplace.Application.Companies;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Payments.Contracts;
using WorkerMarketplace.Application.Payments;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Quotes.Contracts;
using WorkerMarketplace.Application.Quotes;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>
/// Doing the job, step by step, by the person doing it (the individual worker, or the assigned company member or
/// admin): set off, prove arrival with the customer's code, start, hand in the finished work, then finish with the
/// customer's completion code. The customer can instead confirm the work in the app.
/// </summary>
public sealed class BookingWorkService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IBookingCalendar calendar,
    CurrentProviderLookup providers,
    CurrentCompanyLookup companies,
    BookingCodes codes,
    BookingHistory history,
    BookingLookups lookups,
    BookingQuoteLinks quotes,
    FileService files,
    OutboxWriter outbox,
    BookingCharges charges,
    CashPayments cash)
{
    public const int MaxWorkPhotos = 10;

    /// <summary>
    /// POST /bookings/{id}/start-travel: Accepted (or QuotationApproved) → WorkerEnRoute; the customer gets an
    /// arrival code.
    /// </summary>
    public Task<BookingSummary> StartTravelAsync(Guid bookingId, CancellationToken ct) =>
        WorkStepAsync(bookingId, BookingActions.StartTravel, async (booking, now) =>
        {
            booking.Status = BookingStatus.WorkerEnRoute;
            booking.EnRouteAt = now;
            await codes.IssueAsync(booking, BookingCodePurpose.Arrival, now, ct).ConfigureAwait(false);
        }, ct);

    /// <summary>POST /bookings/{id}/verify-arrival: the customer's arrival code moves the job to Arrived.</summary>
    public async Task<BookingSummary> VerifyArrivalAsync(Guid bookingId, BookingCodeInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        return await CodeStepAsync(bookingId, BookingActions.VerifyArrival, BookingCodePurpose.Arrival, input.Code!,
            (booking, now) =>
            {
                booking.Status = BookingStatus.Arrived;
                booking.ArrivedAt = now;
            }, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// POST /bookings/{id}/start-inspection: an inspection visit begins (Arrived → Inspection). The provider then
    /// sends the price for the work.
    /// </summary>
    public Task<BookingSummary> StartInspectionAsync(Guid bookingId, CancellationToken ct) =>
        WorkStepAsync(bookingId, BookingActions.StartInspection, (booking, _) =>
        {
            booking.Status = BookingStatus.Inspection;
            return Task.CompletedTask;
        }, ct);

    /// <summary>
    /// POST /bookings/{id}/start-work: Arrived (or QuotationApproved after arrival) → InProgress. From here the
    /// booking can't be cancelled, only disputed.
    /// A "starting from" service needs an on-site quote first; a quoted job needs its approved price.
    /// </summary>
    public Task<BookingSummary> StartWorkAsync(Guid bookingId, CancellationToken ct) =>
        WorkStepAsync(bookingId, BookingActions.StartWork, async (booking, now) =>
        {
            var priceBasis = await db.Set<Service>().Where(s => s.Id == booking.ServiceId).Select(s => s.PriceBasis)
                .FirstAsync(ct).ConfigureAwait(false);
            if (booking.BookingType == BookingType.FixedPrice && priceBasis == PriceBasis.StartingFrom
                && booking.ApprovedQuoteVersionId is null)
            {
                throw BookingErrors.InvalidState(booking.Status, [],
                    "This job needs an approved on-site quote before work starts.");
            }

            booking.Status = BookingStatus.InProgress;
            booking.WorkStartedAt = now;
        }, ct);

    /// <summary>
    /// POST /bookings/{id}/submit-work: InProgress → WorkSubmitted, with photos of the work and/or notes. The
    /// photos are kept as evidence; the customer gets a completion code.
    /// </summary>
    public Task<BookingSummary> SubmitWorkAsync(Guid bookingId, SubmitWorkRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim();
        return WorkStepAsync(bookingId, BookingActions.SubmitWork, async (booking, now) =>
        {
            if (await quotes.HasPendingExtraWorkAsync(booking.Id, ct).ConfigureAwait(false))
            {
                throw new AppException(ErrorKind.Conflict, QuoteErrors.ExtraWorkPending,
                    "The customer hasn't decided on the extra work yet.");
            }

            var userId = currentUser.RequireUserId();
            foreach (var uploadId in input.PhotoUploadIds ?? [])
            {
                var photo = await files.ClaimUploadAsync(uploadId, FilePurpose.WorkEvidence, userId, null,
                    "photoUploadIds", ct).ConfigureAwait(false);
                if (await db.Set<BookingFile>().AnyAsync(f => f.FileId == photo.Id, ct).ConfigureAwait(false))
                {
                    throw FieldErrors.Invalid("photoUploadIds", "FILE_ALREADY_USED",
                        "That photo is already on a booking.");
                }

                db.Set<BookingFile>().Add(new BookingFile
                {
                    BookingId = booking.Id, FileId = photo.Id, Kind = BookingFileKind.WorkEvidence,
                    UploadedByUserId = userId,
                });
            }

            booking.Status = BookingStatus.WorkSubmitted;
            booking.WorkSubmittedAt = now;
            await codes.IssueAsync(booking, BookingCodePurpose.Completion, now, ct).ConfigureAwait(false);
        }, ct, notes);
    }

    /// <summary>POST /bookings/{id}/verify-completion: the customer's completion code finishes the job.</summary>
    public async Task<BookingSummary> VerifyCompletionAsync(Guid bookingId, BookingCodeInput input,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        return await CodeStepAsync(bookingId, BookingActions.VerifyCompletion, BookingCodePurpose.Completion,
            input.Code!, (booking, now) => Complete(booking, CompletionMethod.CustomerCodeViaProvider, now),
            ct).ConfigureAwait(false);
    }

    /// <summary>
    /// POST /bookings/{id}/confirm-completion: the customer confirms in the app instead of reading out the code.
    /// </summary>
    public async Task<BookingSummary> ConfirmCompletionAsync(Guid bookingId, ConfirmCompletionRequest input,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var customerId = currentUser.RequireUserId();
        var found = await db.Set<Booking>().AsNoTracking()
                        .Where(b => b.PublicId == bookingId && b.CustomerUserId == customerId)
                        .Select(b => new { b.Id, b.ProviderId })
                        .FirstOrDefaultAsync(ct).ConfigureAwait(false)
                    ?? throw AppException.NotFound();

        var completed = await InTransactionAsync(found.Id, found.ProviderId, async (booking, now) =>
        {
            if (booking.Status != BookingStatus.WorkSubmitted)
            {
                throw BookingErrors.InvalidState(booking.Status,
                    AllowedActions.For(booking, BookingCaller.Customer, now));
            }

            // The cash amount can be confirmed together with the job, once the worker has recorded it (C-18).
            if (input.CashAmountConfirmed is not null && !await CashRecordedAsync(booking, ct).ConfigureAwait(false))
            {
                throw FieldErrors.Invalid("cashAmountConfirmed", "NOT_ALLOWED",
                    "No cash amount has been recorded for this job.");
            }

            await codes.InvalidateAsync(booking.Id, BookingCodePurpose.Completion, now, ct).ConfigureAwait(false);
            await CompleteAsync(booking, CompletionMethod.CustomerApp, now, ct).ConfigureAwait(false);
            history.Record(booking, BookingStatus.WorkSubmitted, BookingActions.ConfirmCompletion, customerId,
                ActorRoles.Customer, now);
            if (input.CashAmountConfirmed is { } confirmed)
            {
                await cash.ConfirmAsync(booking, PaymentPurpose.BookingPayment, confirmed, now, ct).ConfigureAwait(false);
            }
        }, ct).ConfigureAwait(false);

        return new BookingSummary(completed.PublicId, completed.BookingNumber, completed.BookingType, completed.Status,
            AllowedActions.For(completed, BookingCaller.Customer, clock.UtcNow.UtcDateTime),
            EstimatedTotal: completed.FinalAmount);
    }

    /// <summary>GET /bookings/{id}/otp/{purpose}: the customer's own code while the booking needs it.</summary>
    public async Task<BookingCodeView> ShowCodeAsync(Guid bookingId, string purpose, CancellationToken ct)
    {
        var (booking, codePurpose) = await CustomerCodeBookingAsync(bookingId, purpose, ct).ConfigureAwait(false);
        return await codes.ShowAsync(booking.Id, codePurpose, clock.UtcNow.UtcDateTime, ct).ConfigureAwait(false);
    }

    /// <summary>POST /bookings/{id}/otp/{purpose}/regenerate: a new code replaces the old one.</summary>
    public async Task<BookingCodeView> RegenerateCodeAsync(Guid bookingId, string purpose, CancellationToken ct)
    {
        var (found, codePurpose) = await CustomerCodeBookingAsync(bookingId, purpose, ct).ConfigureAwait(false);
        await InTransactionAsync(found.Id, found.ProviderId, async (booking, now) =>
        {
            if (booking.Status != StatusFor(codePurpose))
            {
                throw BookingErrors.NoCodeNow();
            }

            await codes.IssueAsync(booking, codePurpose, now, ct).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
        return await codes.ShowAsync(found.Id, codePurpose, clock.UtcNow.UtcDateTime, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// A step done by the person doing the job: find the booking and check the caller, then under the provider's
    /// lock check the status again, apply the change and record it.
    /// </summary>
    private async Task<BookingSummary> WorkStepAsync(Guid bookingId, string action,
        Func<Booking, DateTime, Task> change, CancellationToken ct, string? note = null)
    {
        var job = await MyJobAsync(bookingId, ct).ConfigureAwait(false);
        var updated = await InTransactionAsync(job.BookingId, job.ProviderId, async (booking, now) =>
        {
            var fromStatus = booking.Status;
            EnsureNextStep(booking, action, job.Caller, now);
            await change(booking, now).ConfigureAwait(false);
            history.Record(booking, fromStatus, action, currentUser.RequireUserId(),
                AllowedActions.ActorRoleOf(job.Caller), now, note: note);
        }, ct).ConfigureAwait(false);
        return await SummaryAsync(updated, job.Caller, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// A step that needs the customer's code. The code is checked before the transaction, so wrong tries are
    /// counted even though the request fails; it is then used up together with the status change.
    /// </summary>
    private async Task<BookingSummary> CodeStepAsync(Guid bookingId, string action, BookingCodePurpose purpose,
        string typedCode, Action<Booking, DateTime> change, CancellationToken ct)
    {
        var job = await MyJobAsync(bookingId, ct).ConfigureAwait(false);
        var current = await db.Set<Booking>().AsNoTracking().FirstAsync(b => b.Id == job.BookingId, ct)
            .ConfigureAwait(false);
        EnsureNextStep(current, action, job.Caller, clock.UtcNow.UtcDateTime);
        var otp = await codes.CheckAsync(job.BookingId, purpose, typedCode, clock.UtcNow.UtcDateTime, ct)
            .ConfigureAwait(false);

        var userId = currentUser.RequireUserId();
        var updated = await InTransactionAsync(job.BookingId, job.ProviderId, async (booking, now) =>
        {
            var fromStatus = booking.Status;
            EnsureNextStep(booking, action, job.Caller, now);
            await codes.ConsumeAsync(otp, userId, now, booking, ct).ConfigureAwait(false);
            change(booking, now);
            if (booking.Status == BookingStatus.Completed)
            {
                await FinishAssignmentAsync(booking, now, ct).ConfigureAwait(false);
            }

            history.Record(booking, fromStatus, action, userId, AllowedActions.ActorRoleOf(job.Caller), now);
        }, ct).ConfigureAwait(false);
        return await SummaryAsync(updated, job.Caller, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// POST /bookings/{id}/extra-work-flags: the company member on the job tells the company admin that more work is
    /// needed, with photos if useful. The admin answers with an extra-work price; the flag alone holds nothing back.
    /// </summary>
    public async Task<ExtraWorkFlagCreated> FlagExtraWorkAsync(Guid bookingId, ExtraWorkFlagRequest input,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var job = await MyJobAsync(bookingId, ct).ConfigureAwait(false);
        if (job.Caller != BookingCaller.CompanyMember)
        {
            throw new AppException(ErrorKind.Forbidden, ErrorCodes.Forbidden,
                "Only a company member flags extra work; send the customer a price instead.");
        }

        var userId = currentUser.RequireUserId();
        ExtraWorkFlag? flag = null;
        var booking = await InTransactionAsync(job.BookingId, job.ProviderId, async (booking, now) =>
        {
            if (booking.Status != BookingStatus.InProgress)
            {
                throw BookingErrors.InvalidState(booking.Status, [], "Extra work can be flagged only during the work.");
            }

            flag = new ExtraWorkFlag { BookingId = booking.Id, FlaggedByUserId = userId, Note = input.Note!.Trim() };
            db.Set<ExtraWorkFlag>().Add(flag);
            foreach (var uploadId in input.UploadIds ?? [])
            {
                var photo = await files.ClaimUploadAsync(uploadId, FilePurpose.BookingPhoto, userId, null,
                    "uploadIds", ct).ConfigureAwait(false);
                if (await db.Set<BookingFile>().AnyAsync(f => f.FileId == photo.Id, ct).ConfigureAwait(false))
                {
                    throw FieldErrors.Invalid("uploadIds", "UPLOAD_INVALID", "That photo is already on a booking.");
                }

                db.Set<BookingFile>().Add(new BookingFile
                {
                    BookingId = booking.Id, FileId = photo.Id, Kind = BookingFileKind.ExtraWorkPhoto,
                    UploadedByUserId = userId,
                });
            }

            outbox.Add("extra-work.flagged", new { bookingId = booking.PublicId, flagId = flag.PublicId },
                $"extra-work.flagged:{flag.PublicId}");
        }, ct).ConfigureAwait(false);

        return new ExtraWorkFlagCreated(flag!.PublicId, booking.PublicId, flag.CreatedAt, Resolved: false);
    }

    /// <summary>
    /// POST /bookings/{id}/cash/record: the person doing the job records the cash received — for the job from hand-in,
    /// or a cancellation fee on a cancelled booking (FR-PAY-002, FR-PAY-016).
    /// </summary>
    public async Task<CashRecorded> RecordCashAsync(Guid bookingId, CashAmountInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var job = await MyJobAsync(bookingId, ct).ConfigureAwait(false);
        var userId = currentUser.RequireUserId();
        Payment? item = null;
        await InTransactionAsync(job.BookingId, job.ProviderId, async (booking, now) =>
        {
            item = await cash.RecordAsync(booking, Enum.Parse<PaymentPurpose>(input.Purpose!), input.Amount!.Value,
                userId, now, ct).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
        return new CashRecorded(item!.PublicId, item.Purpose, item.Status, item.Amount, item.CashRecordedAmount!.Value,
            item.CashRecordedAmount != item.Amount,
            item.Status == PaymentStatus.Pending && item.CustomerConfirmedAmount is null);
    }

    private async Task<bool> CashRecordedAsync(Booking booking, CancellationToken ct) =>
        await db.Set<Payment>().AnyAsync(p => p.BookingId == booking.Id && p.Purpose == PaymentPurpose.BookingPayment
                                              && p.Status == PaymentStatus.Pending && p.Method == PaymentMethod.Cash
                                              && p.CashRecordedAmount != null, ct).ConfigureAwait(false);

    /// <summary>The action must be the job's next step right now, or the answer says where the booking is.</summary>
    private static void EnsureNextStep(Booking booking, string action, BookingCaller caller, DateTime now)
    {
        var allowed = AllowedActions.For(booking, caller, now, hasMember: true, assignedToCaller: true);
        if (!allowed.Contains(action))
        {
            throw BookingErrors.InvalidState(booking.Status, allowed);
        }
    }

    /// <summary>
    /// The booking is a job of the caller's provider and the caller does it: an individual worker always; in a
    /// company, the member (or admin) on the current assignment. A member who never had the job gets "not found";
    /// a company admin who isn't assigned gets 403, or 409 when nobody is assigned yet.
    /// </summary>
    private async Task<MyJob> MyJobAsync(Guid bookingId, CancellationToken ct)
    {
        var (provider, membership) = await providers.FindMyWorkplaceAsync(ct).ConfigureAwait(false);
        var caller = BookingCallers.Of(membership, currentUser);
        var booking = await db.Set<Booking>().AsNoTracking()
            .Where(b => b.PublicId == bookingId && b.ProviderId == provider.Id)
            .Select(b => new { b.Id, b.ProviderId })
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (booking is null)
        {
            throw caller == BookingCaller.CompanyAdmin
                ? await companies.DenyOtherCompanyAsync("Booking", bookingId, ct).ConfigureAwait(false)
                : AppException.NotFound();
        }

        if (membership is null)
        {
            return new MyJob(booking.Id, booking.ProviderId, caller);
        }

        var assignments = await db.Set<BookingAssignment>().AsNoTracking()
            .Where(a => a.BookingId == booking.Id)
            .Select(a => new { a.MemberUserId, a.IsActive })
            .ToListAsync(ct).ConfigureAwait(false);
        var current = assignments.FirstOrDefault(a => a.IsActive);
        if (current?.MemberUserId == membership.UserId)
        {
            return new MyJob(booking.Id, booking.ProviderId, caller);
        }

        if (caller == BookingCaller.CompanyAdmin)
        {
            throw current is null ? BookingErrors.NoMemberYet() : BookingErrors.NotYourJob();
        }

        throw assignments.Any(a => a.MemberUserId == membership.UserId)
            ? BookingErrors.NotYourJob()
            : AppException.NotFound();
    }

    /// <summary>The customer's own booking, and the code purpose named in the URL.</summary>
    private async Task<(Booking Booking, BookingCodePurpose Purpose)> CustomerCodeBookingAsync(Guid bookingId,
        string purpose, CancellationToken ct)
    {
        var codePurpose = purpose switch
        {
            "arrival" => BookingCodePurpose.Arrival,
            "completion" => BookingCodePurpose.Completion,
            _ => throw AppException.NotFound(),
        };
        var customerId = currentUser.RequireUserId();
        var booking = await db.Set<Booking>().AsNoTracking()
                          .FirstOrDefaultAsync(b => b.PublicId == bookingId && b.CustomerUserId == customerId, ct)
                          .ConfigureAwait(false)
                      ?? throw AppException.NotFound();
        if (booking.Status != StatusFor(codePurpose))
        {
            throw BookingErrors.NoCodeNow();
        }

        return (booking, codePurpose);
    }

    private static BookingStatus StatusFor(BookingCodePurpose purpose) =>
        purpose == BookingCodePurpose.Arrival ? BookingStatus.WorkerEnRoute : BookingStatus.WorkSubmitted;

    /// <summary>Lock the provider, read the booking fresh, apply the change and save, all in one transaction.</summary>
    private async Task<Booking> InTransactionAsync(long bookingId, long providerId,
        Func<Booking, DateTime, Task> change, CancellationToken ct)
    {
        Booking? booking = null;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            await calendar.LockProviderAsync(providerId, attemptToken).ConfigureAwait(false);
            booking = await db.Set<Booking>().FirstAsync(b => b.Id == bookingId, attemptToken).ConfigureAwait(false);
            await db.Entry(booking).ReloadAsync(attemptToken).ConfigureAwait(false);
            await change(booking, clock.UtcNow.UtcDateTime).ConfigureAwait(false);
            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
        return booking!;
    }

    /// <summary>The job is done: the price becomes final and the provider's completed-job count goes up.</summary>
    /// <summary>
    /// An admin completes a submitted job without the customer's confirmation (D-015): the same steps as the
    /// customer confirming — what is owed becomes due, the job counts for the provider. The caller holds the
    /// transaction and the provider lock and has checked the rules.
    /// </summary>
    internal async Task CompleteByStaffAsync(Booking booking, long staffUserId, string actorRole, string note,
        DateTime now, CancellationToken ct, string action = BookingActions.CompleteManual, bool recordHistory = true)
    {
        var fromStatus = booking.Status;
        await codes.InvalidateAsync(booking.Id, BookingCodePurpose.Completion, now, ct).ConfigureAwait(false);
        await CompleteAsync(booking, CompletionMethod.AdminManual, now, ct).ConfigureAwait(false);
        if (recordHistory)
        {
            history.Record(booking, fromStatus, action, staffUserId, actorRole, now,
                note: note.Length > 500 ? note[..500] : note);
        }
    }

    private static void Complete(Booking booking, CompletionMethod method, DateTime now)
    {
        booking.Status = BookingStatus.Completed;
        booking.CompletedAt = now;
        booking.CompletionMethod = method;
        booking.FinalAmount ??= booking.EstimatedTotal;
    }

    private async Task CompleteAsync(Booking booking, CompletionMethod method, DateTime now, CancellationToken ct)
    {
        Complete(booking, method, now);
        await FinishAssignmentAsync(booking, now, ct).ConfigureAwait(false);
    }

    /// <summary>Ends the current assignment as completed and counts the job for the provider.</summary>
    private async Task FinishAssignmentAsync(Booking booking, DateTime now, CancellationToken ct)
    {
        var assignment = await db.Set<BookingAssignment>()
            .FirstOrDefaultAsync(a => a.BookingId == booking.Id && a.IsActive, ct).ConfigureAwait(false);
        if (assignment is not null)
        {
            assignment.IsActive = false;
            assignment.EndedAt = now;
            assignment.EndReason = AssignmentEndReason.Completed;
        }

        var provider = await db.Set<Provider>().FirstAsync(p => p.Id == booking.ProviderId, ct).ConfigureAwait(false);
        provider.CompletedJobCount++;

        // What the customer owes now becomes due (D-104 step 9.2).
        await charges.OnCompletedAsync(booking, ct).ConfigureAwait(false);
    }

    private async Task<BookingSummary> SummaryAsync(Booking booking, BookingCaller caller, CancellationToken ct)
    {
        var member = await lookups.MemberOfBookingAsync(booking.Id, ct).ConfigureAwait(false);
        return new BookingSummary(booking.PublicId, booking.BookingNumber, booking.BookingType, booking.Status,
            AllowedActions.For(booking, caller, clock.UtcNow.UtcDateTime, hasMember: member is not null,
                assignedToCaller: true),
            EstimatedTotal: booking.FinalAmount ?? booking.EstimatedTotal, Member: member);
    }

    private sealed record MyJob(long BookingId, long ProviderId, BookingCaller Caller);
}
