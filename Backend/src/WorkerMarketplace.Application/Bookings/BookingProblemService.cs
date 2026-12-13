using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Communication;
using WorkerMarketplace.Application.Companies;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Trust;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>
/// Reporting a problem with the work. The customer can do it instead of confirming handed-in work, and either side
/// can do it up to 7 days after the job was completed. The booking becomes <c>Disputed</c>, which holds back any
/// payout or refund, and a dispute case is opened for the support team with the description and photos.
/// </summary>
public sealed class BookingProblemService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IBookingCalendar calendar,
    ICaseNumbers caseNumbers,
    CurrentProviderLookup providers,
    CurrentCompanyLookup companies,
    BookingCodes codes,
    BookingHistory history,
    FileService files,
    OutboxWriter outbox)
{
    public const int MaxPhotos = 5;
    public const int DisputeWindowDays = 7;
    public const string DisputeWindowClosed = "DISPUTE_WINDOW_CLOSED";

    /// <summary>POST /bookings/{id}/report-problem.</summary>
    public async Task<ProblemReported> ReportAsync(Guid bookingId, ReportProblemRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var side = await SideAsync(ct).ConfigureAwait(false);
        var category = await CategoryAsync(input.CategoryCode!, ct).ConfigureAwait(false);
        var key = await FindAsync(bookingId, side, ct).ConfigureAwait(false);

        Booking? booking = null;
        SupportCase? dispute = null;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            await calendar.LockProviderAsync(key.ProviderId, attemptToken).ConfigureAwait(false);
            booking = await db.Set<Booking>().FirstAsync(b => b.Id == key.Id, attemptToken).ConfigureAwait(false);
            await db.Entry(booking).ReloadAsync(attemptToken).ConfigureAwait(false);
            var now = clock.UtcNow.UtcDateTime;
            EnsureCanReport(booking, side.Caller, now);

            var fromStatus = booking.Status;
            booking.Status = BookingStatus.Disputed;
            booking.HasOpenDispute = true;
            await codes.InvalidateAsync(booking.Id, BookingCodePurpose.Completion, now, attemptToken)
                .ConfigureAwait(false);
            dispute = await OpenCaseAsync(booking, side, category.Id, now, attemptToken).ConfigureAwait(false);
            await AddEvidenceAsync(dispute, input, side.UserId, attemptToken).ConfigureAwait(false);
            history.Record(booking, fromStatus, BookingActions.ReportProblem, side.UserId,
                AllowedActions.ActorRoleOf(side.Caller), now, category.Id);
            outbox.Add("booking.disputed",
                new { bookingId = booking.PublicId, caseId = dispute.PublicId, caseNumber = dispute.CaseNumber },
                $"booking.disputed:{dispute.PublicId}");
            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        var disputed = booking!;
        return new ProblemReported(disputed.PublicId, disputed.BookingNumber, disputed.BookingType, disputed.Status,
            new CaseReference(dispute!.PublicId, dispute.CaseNumber), []);
    }

    /// <summary>
    /// Handed-in work can be disputed only by the customer; a completed job by either side within the window. Each
    /// refusal says why, so the app can explain it.
    /// </summary>
    private static void EnsureCanReport(Booking booking, BookingCaller caller, DateTime now)
    {
        if (AllowedActions.CanReportProblem(booking, caller, now))
        {
            return;
        }

        if (booking.Status == BookingStatus.WorkSubmitted)
        {
            throw new AppException(ErrorKind.Forbidden, ErrorCodes.Forbidden,
                "Only the customer can report a problem before the job is completed.");
        }

        if (booking.Status == BookingStatus.Completed)
        {
            throw new AppException(ErrorKind.BusinessRule, DisputeWindowClosed,
                $"Problems can be reported up to {DisputeWindowDays} days after the job was completed.");
        }

        throw BookingErrors.InvalidState(booking.Status, AllowedActions.For(booking, caller, now),
            "A problem can be reported only after the work is handed in.");
    }

    /// <summary>The dispute is against the other side: the provider's owner, or the customer.</summary>
    private async Task<SupportCase> OpenCaseAsync(Booking booking, CallerSide side, int categoryId, DateTime now,
        CancellationToken ct)
    {
        var againstUserId = side.Caller == BookingCaller.Customer
            ? await db.Set<Provider>().Where(p => p.Id == booking.ProviderId).Select(p => p.OwnerUserId)
                .FirstAsync(ct).ConfigureAwait(false)
            : booking.CustomerUserId;
        var (firstResponseDue, resolutionDue) = SupportHours.DisputeDueDates(now);
        var dispute = new SupportCase
        {
            CaseNumber = await caseNumbers.NextCaseNumberAsync(ct).ConfigureAwait(false),
            Type = CaseType.Dispute,
            CategoryReasonCodeId = categoryId,
            BookingId = booking.Id,
            RaisedByUserId = side.UserId,
            RaisedByRole = AllowedActions.ActorRoleOf(side.Caller),
            AgainstUserId = againstUserId,
            Status = CaseStatus.Open,
            FirstResponseDueAt = firstResponseDue,
            ResolutionDueAt = resolutionDue,
        };
        db.Set<SupportCase>().Add(dispute);

        // The messages need the case's id.
        await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);
        return dispute;
    }

    /// <summary>The description is the first message; each photo is its own message, kept as evidence.</summary>
    private async Task AddEvidenceAsync(SupportCase dispute, ReportProblemRequest input, long userId,
        CancellationToken ct)
    {
        var description = PartiesMessage(dispute, userId);
        description.Body = input.Description!.Trim();
        db.Set<CaseMessage>().Add(description);
        foreach (var uploadId in input.UploadIds ?? [])
        {
            var photo = await files.ClaimUploadAsync(uploadId, FilePurpose.CaseEvidence, userId, null, "uploadIds", ct)
                .ConfigureAwait(false);
            if (await db.Set<CaseMessage>().AnyAsync(m => m.FileId == photo.Id, ct).ConfigureAwait(false))
            {
                throw FieldErrors.Invalid("uploadIds", "UPLOAD_INVALID", "That photo is already on a case.");
            }

            var evidence = PartiesMessage(dispute, userId);
            evidence.FileId = photo.Id;
            db.Set<CaseMessage>().Add(evidence);
        }
    }

    /// <summary>A message both sides of the case can read.</summary>
    private static CaseMessage PartiesMessage(SupportCase dispute, long userId) => new()
    {
        CaseId = dispute.Id,
        AuthorUserId = userId,
        Visibility = CaseMessageVisibility.Parties,
    };

    private async Task<ReasonCode> CategoryAsync(string code, CancellationToken ct) =>
        await db.Set<ReasonCode>().AsNoTracking()
            .FirstOrDefaultAsync(r => r.ListCode == ReasonLists.ProblemReport && r.Code == code && r.IsActive, ct)
            .ConfigureAwait(false)
        ?? throw FieldErrors.Invalid("categoryCode", "INVALID_VALUE", "Please choose a problem from the list.");

    // ---------- who is asking ----------

    /// <summary>
    /// The customer, or the provider side (individual worker or company admin, also while suspended). Company members
    /// can't report; they tell their company admin.
    /// </summary>
    private async Task<CallerSide> SideAsync(CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        if (currentUser.Role == nameof(RoleId.Customer))
        {
            return new CallerSide(BookingCaller.Customer, userId, null);
        }

        if (currentUser.Role is nameof(RoleId.IndividualWorker) or nameof(RoleId.CompanyAdmin))
        {
            var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
            var caller = provider.Type == ProviderType.Company
                ? BookingCaller.CompanyAdmin
                : BookingCaller.IndividualWorker;
            return new CallerSide(caller, userId, provider);
        }

        throw new AppException(ErrorKind.Forbidden, ErrorCodes.Forbidden,
            "Only the customer or the provider can report a problem. Team members tell their company admin.");
    }

    private async Task<Booking> FindAsync(Guid bookingId, CallerSide side, CancellationToken ct)
    {
        var booking = await db.Set<Booking>().AsNoTracking().FirstOrDefaultAsync(b => b.PublicId == bookingId, ct)
            .ConfigureAwait(false);
        if (side.Provider is null)
        {
            return booking is not null && booking.CustomerUserId == side.UserId
                ? booking
                : throw AppException.NotFound();
        }

        if (booking is not null && booking.ProviderId == side.Provider.Id)
        {
            return booking;
        }

        throw side.Caller == BookingCaller.CompanyAdmin
            ? await companies.DenyOtherCompanyAsync("Booking", bookingId, ct).ConfigureAwait(false)
            : AppException.NotFound();
    }

    private sealed record CallerSide(BookingCaller Caller, long UserId, Provider? Provider);
}
