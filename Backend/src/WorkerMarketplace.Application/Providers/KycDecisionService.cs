using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// The reviewer's actions on an application: take it for review, record checks, and approve, reject or ask for
/// changes. An application moves Submitted, then UnderReview, then to a decision.
/// </summary>
public sealed class KycDecisionService(
    IAppDbContext db,
    IClock clock,
    ICurrentUser currentUser,
    AuditTrail audit,
    IUserAccessNotifier accessNotifier,
    IOptions<ProviderOptions> options,
    ApplicationLookup lookup,
    ApplicationSnapshotReader snapshots,
    ApprovalEffects approvalEffects)
{
    /// <summary>
    /// Takes a submitted application. If two reviewers try at once, one wins and the other is told who has it.
    /// </summary>
    public async Task<StartReviewResult> StartReviewAsync(Guid applicationId, CancellationToken ct)
    {
        var application = await lookup.FindSubmittedAsync(applicationId, ct).ConfigureAwait(false);
        var now = clock.UtcNow.UtcDateTime;
        var reviewerId = currentUser.RequireUserId();
        var taken = await db.Set<ProviderApplication>()
            .Where(a => a.Id == application.Id && a.Status == ApplicationStatus.Submitted)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(a => a.Status, ApplicationStatus.UnderReview)
                .SetProperty(a => a.ReviewStartedAt, now)
                .SetProperty(a => a.ReviewedByUserId, reviewerId), ct)
            .ConfigureAwait(false);
        if (taken == 0)
        {
            throw await AlreadyTakenAsync(application, ct).ConfigureAwait(false);
        }

        if (await FirstRoundProviderAsync(application, ct).ConfigureAwait(false) is { } provider)
        {
            provider.Status = ProviderStatus.UnderReview;
        }

        audit.Add("kyc.start-review", "ProviderApplication", application.PublicId.ToString(), reviewerId,
            currentUser.StaffRole());
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        var reviewer = await db.Set<User>()
            .Where(u => u.Id == reviewerId)
            .Select(u => new PersonRef(u.PublicId, u.FullName))
            .FirstAsync(ct).ConfigureAwait(false);
        return new StartReviewResult(application.PublicId, ApplicationStatus.UnderReview, reviewer,
            ReviewActions.For(ApplicationStatus.UnderReview));
    }

    /// <summary>Adds a checklist result. Checks are an aid only; they never block a decision.</summary>
    public async Task<CheckResult> RecordCheckAsync(Guid applicationId, CheckRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var application = await lookup.FindSubmittedAsync(applicationId, ct).ConfigureAwait(false);
        if (application.Status != ApplicationStatus.UnderReview)
        {
            throw ProviderErrors.WrongState(application);
        }

        var now = clock.UtcNow.UtcDateTime;
        db.Set<ApplicationCheck>().Add(new ApplicationCheck
        {
            ApplicationId = application.Id,
            CheckCode = request.CheckCode!,
            Passed = request.Passed!.Value,
            CheckedByUserId = currentUser.RequireUserId(),
            CheckedAt = now,
            Note = InputText.TrimOrNull(request.Note),
        });
        audit.Add("kyc.check", "ProviderApplication", application.PublicId.ToString(), currentUser.RequireUserId(),
            currentUser.StaffRole(), after: new { request.CheckCode, request.Passed });
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return new CheckResult(request.CheckCode!, request.Passed!.Value, now);
    }

    /// <summary>
    /// Approves an application once its documents are complete and the applicant is 18 or older. What approval
    /// changes depends on the kind of application; see <see cref="ApprovalEffects"/>.
    /// </summary>
    public async Task<ApproveResult> ApproveAsync(Guid applicationId, ApproveRequest request, string? ifMatch,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var application = await lookup.FindSubmittedAsync(applicationId, ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(application.RowVersion));
        if (application.Status != ApplicationStatus.UnderReview)
        {
            throw ProviderErrors.WrongState(application);
        }

        var snapshot = await snapshots.ReadAsync(application, ct).ConfigureAwait(false);
        EnsureReadyToApprove(application, snapshot);

        var now = clock.UtcNow.UtcDateTime;
        var badges = new List<string>();
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            application.Status = ApplicationStatus.Approved;
            application.ReviewedAt = now;
            application.ReviewedByUserId = currentUser.RequireUserId();
            application.DecisionNote = InputText.TrimOrNull(request.Note);
            var applicant = await approvalEffects.ApplyAsync(application, snapshot, now, badges, token)
                .ConfigureAwait(false);

            // The draft's values are live now.
            application.DraftJson = null;
            audit.Add("kyc.approve", "ProviderApplication", application.PublicId.ToString(), currentUser.RequireUserId(),
                currentUser.StaffRole(), after: new { type = application.Type.ToString(), badges },
                note: application.DecisionNote);
            await db.SaveOrReportConflictAsync(token).ConfigureAwait(false);
            if (transaction is not null)
            {
                await transaction.CommitAsync(token).ConfigureAwait(false);
            }

            accessNotifier.Changed(applicant.PublicId);
        }, ct).ConfigureAwait(false);

        return new ApproveResult(application.PublicId, ApplicationStatus.Approved, badges);
    }

    /// <summary>
    /// Rejects an application. After a first round the applicant may apply again once the waiting period is over;
    /// a re-review's draft is dropped and the verified data stays as it was.
    /// </summary>
    public async Task<DecisionResult> RejectAsync(Guid applicationId, DecisionRequest request, string? ifMatch,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (application, isReReview) = await OpenForDecisionAsync(applicationId, ifMatch, ct).ConfigureAwait(false);
        var now = clock.UtcNow.UtcDateTime;
        RecordDecision(application, ApplicationStatus.Rejected, request, now);

        DateTime? reapplyAllowedAfter = null;
        if (!isReReview && await FirstRoundProviderAsync(application, ct).ConfigureAwait(false) is { } provider)
        {
            reapplyAllowedAfter = now.AddDays(options.Value.ReapplyDays);
            provider.Status = ProviderStatus.Rejected;
            provider.ReapplyAllowedAfter = reapplyAllowedAfter;
        }

        if (isReReview)
        {
            application.DraftJson = null;
        }

        await ResumeBookingAfterRejectedIdAsync(application, ct).ConfigureAwait(false);
        audit.Add("kyc.reject", "ProviderApplication", application.PublicId.ToString(), currentUser.RequireUserId(),
            currentUser.StaffRole(), after: new { reasonCode = request.Reason!.Code }, note: application.DecisionNote);
        await db.SaveOrReportConflictAsync(ct).ConfigureAwait(false);
        await NotifyApplicantAsync(application, ct).ConfigureAwait(false);
        return new DecisionResult(ApplicationStatus.Rejected, reapplyAllowedAfter);
    }

    /// <summary>Asks the applicant to fix something; their resubmission becomes a new round.</summary>
    public async Task<DecisionResult> RequestChangesAsync(Guid applicationId, DecisionRequest request, string? ifMatch,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (application, isReReview) = await OpenForDecisionAsync(applicationId, ifMatch, ct).ConfigureAwait(false);
        RecordDecision(application, ApplicationStatus.ChangesRequested, request, clock.UtcNow.UtcDateTime);
        if (!isReReview && await FirstRoundProviderAsync(application, ct).ConfigureAwait(false) is { } provider)
        {
            provider.Status = ProviderStatus.ChangesRequested;
        }

        audit.Add("kyc.request-changes", "ProviderApplication", application.PublicId.ToString(),
            currentUser.RequireUserId(), currentUser.StaffRole(), after: new { reasonCode = request.Reason!.Code },
            note: application.DecisionNote);
        await db.SaveOrReportConflictAsync(ct).ConfigureAwait(false);
        await NotifyApplicantAsync(application, ct).ConfigureAwait(false);
        return new DecisionResult(ApplicationStatus.ChangesRequested, null);
    }

    private async Task<AppException> AlreadyTakenAsync(ProviderApplication application, CancellationToken ct)
    {
        await db.Entry(application).ReloadAsync(ct).ConfigureAwait(false);
        var holder = application.ReviewedByUserId is { } holderId
            ? await db.Set<User>()
                .Where(u => u.Id == holderId)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync(ct).ConfigureAwait(false)
            : null;
        return ProviderErrors.WrongState(application, holder);
    }

    private void EnsureReadyToApprove(ProviderApplication application, ApplicationSnapshot snapshot)
    {
        var missing = RequiredDocuments.MissingFor(application.Type, snapshot.Documents);
        if (missing.Count > 0)
        {
            throw new AppException(ErrorKind.BusinessRule, ProviderErrors.DocumentsMissing,
                "Required documents are missing.",
                new Dictionary<string, string[]> { ["documents"] = [.. missing] });
        }

        var today = NepalCalendar.Today(clock);
        if (application.Type != ApplicationType.Company
            && (snapshot.Personal is null || NepalCalendar.AgeOn(snapshot.Personal.DateOfBirth, today) < 18))
        {
            throw new AppException(ErrorKind.BusinessRule, ProviderErrors.ApplicantUnder18,
                "Providers must be 18 or older.");
        }
    }

    /// <summary>An application under review, with a matching ETag, and whether it is a re-review.</summary>
    private async Task<(ProviderApplication Application, bool IsReReview)> OpenForDecisionAsync(Guid applicationId,
        string? ifMatch, CancellationToken ct)
    {
        var application = await lookup.FindSubmittedAsync(applicationId, ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(application.RowVersion));
        if (application.Status != ApplicationStatus.UnderReview)
        {
            throw ProviderErrors.WrongState(application);
        }

        return (application, await lookup.IsReReviewAsync(application, ct).ConfigureAwait(false));
    }

    private void RecordDecision(ProviderApplication application, ApplicationStatus status, DecisionRequest request,
        DateTime now)
    {
        application.Status = status;
        application.DecisionNote = request.Reason!.Text!.Trim();
        application.ReviewedAt = now;
        application.ReviewedByUserId = currentUser.RequireUserId();
    }

    /// <summary>
    /// The individual or company provider whose status follows this round. Only first rounds: an approved provider
    /// keeps its status during a re-review.
    /// </summary>
    private async Task<Provider?> FirstRoundProviderAsync(ProviderApplication application, CancellationToken ct) =>
        application.Type is ApplicationType.Individual or ApplicationType.Company
        && application.ProviderId is { } providerId
            ? await db.Set<Provider>()
                .FirstOrDefaultAsync(p => p.Id == providerId && p.ApprovedAt == null, ct).ConfigureAwait(false)
            : null;

    /// <summary>After a rejected ID change the old verified ID stays in force, so the person is bookable again.</summary>
    private async Task ResumeBookingAfterRejectedIdAsync(ProviderApplication application, CancellationToken ct)
    {
        if (application.Type is not (ApplicationType.IdChange or ApplicationType.Member))
        {
            return;
        }

        var worker = await db.Set<WorkerProfile>()
            .FirstOrDefaultAsync(w => w.UserId == application.ApplicantUserId, ct).ConfigureAwait(false);
        if (worker is not null)
        {
            worker.IdChangePendingReview = false;
        }
    }

    /// <summary>
    /// A decision may change the applicant's roles or approval, so their cached access facts are refreshed.
    /// </summary>
    private async Task NotifyApplicantAsync(ProviderApplication application, CancellationToken ct)
    {
        var publicId = await db.Set<User>()
            .Where(u => u.Id == application.ApplicantUserId)
            .Select(u => u.PublicId)
            .FirstAsync(ct).ConfigureAwait(false);
        accessNotifier.Changed(publicId);
    }
}
