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
/// Submits an application for review. Every step is checked again (age, current price ranges, enabled areas) and
/// the provider agreement is recorded. Resubmitting after "changes requested" creates a new round linked to the
/// old one, which stays as history.
/// </summary>
public sealed class ApplicationSubmissionService(
    IAppDbContext db,
    IClock clock,
    ICurrentUser currentUser,
    AuditTrail audit,
    IOptions<TermsOptions> terms,
    ApplicationLookup lookup,
    ApplicationSnapshotReader snapshots,
    ApplicationViewBuilder views)
{
    public async Task<ApplicationView> SubmitAsync(Guid applicationId, SubmitApplicationRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var application = await lookup.FindOwnAsync(applicationId, ct).ConfigureAwait(false);
        if (application.Status is not (ApplicationStatus.Draft or ApplicationStatus.ChangesRequested))
        {
            throw AlreadySubmitted();
        }

        var termsVersion = RequireCurrentTerms(request);
        var snapshot = await snapshots.ReadAsync(application, ct).ConfigureAwait(false);
        ThrowIfIncomplete(snapshot);

        var now = clock.UtcNow.UtcDateTime;
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            var round = application.Status == ApplicationStatus.ChangesRequested
                ? await StartNewRoundAsync(application, snapshot, token).ConfigureAwait(false)
                : application;
            await ClaimRoundAsync(application, round, now, token).ConfigureAwait(false);
            if (!snapshot.IsReReview)
            {
                await ApplyFirstRoundEffectsAsync(application, snapshot, token).ConfigureAwait(false);
            }

            await PauseBookingForNewIdAsync(application, snapshot, token).ConfigureAwait(false);
            RecordAgreement(application.ApplicantUserId, termsVersion, now);
            audit.Add("kyc.submit", "ProviderApplication", round.PublicId.ToString(), currentUser.RequireUserId(),
                currentUser.ApplicantRole(),
                after: new { type = application.Type.ToString(), resubmission = round.Id != application.Id });
            await db.SaveChangesAsync(token).ConfigureAwait(false);
            if (transaction is not null)
            {
                await transaction.CommitAsync(token).ConfigureAwait(false);
            }

            await db.Entry(round).ReloadAsync(token).ConfigureAwait(false);
            return await views.BuildAsync(round, token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }

    private static AppException AlreadySubmitted() =>
        ProviderErrors.Conflict(ProviderErrors.InvalidStateTransition, "This application was already submitted.");

    /// <summary>The applicant must have accepted the agreement version in force now.</summary>
    private string RequireCurrentTerms(SubmitApplicationRequest request)
    {
        var currentVersion = terms.Value.ProviderAgreementVersion;
        if (string.IsNullOrEmpty(currentVersion) || request.ProviderAgreementVersion != currentVersion)
        {
            throw new AppException(ErrorKind.Conflict, ProviderErrors.TermsVersionOutdated,
                    "The provider agreement has changed. Please read it again.")
                .WithDetail("currentVersion", currentVersion);
        }

        return currentVersion;
    }

    /// <summary>Lists every step that still needs attention. A rejected document counts as missing here.</summary>
    private static void ThrowIfIncomplete(ApplicationSnapshot snapshot)
    {
        var problems = snapshot.Problems
            .Where(step => step.Value.Count > 0)
            .ToDictionary(
                step => step.Key,
                step => step.Value
                    .Select(code => code == ApplicationStepChecker.RejectedDocument ? "MISSING" : code)
                    .ToArray());
        if (problems.Count > 0)
        {
            throw new AppException(ErrorKind.BusinessRule, ProviderErrors.ApplicationIncomplete,
                "Some steps still need attention.", problems);
        }
    }

    /// <summary>
    /// A new round after "changes requested", carrying over the values and the documents (rejected ones become pending).
    /// </summary>
    private async Task<ProviderApplication> StartNewRoundAsync(ProviderApplication previous, ApplicationSnapshot snapshot,
        CancellationToken ct)
    {
        var round = new ProviderApplication
        {
            Type = previous.Type,
            ApplicantUserId = previous.ApplicantUserId,
            ProviderId = previous.ProviderId,
            CompanyProviderId = previous.CompanyProviderId,
            DraftJson = previous.DraftJson,
            PreviousApplicationId = previous.Id,
            CurrentStep = previous.CurrentStep,
        };
        db.Set<ProviderApplication>().Add(round);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        foreach (var document in snapshot.Documents)
        {
            db.Set<KycDocument>().Add(new KycDocument
            {
                ApplicationId = round.Id,
                OwnerUserId = document.OwnerUserId,
                DocumentType = document.DocumentType,
                FileId = document.FileId,
                ReviewStatus = document.ReviewStatus == KycReviewStatus.Rejected
                    ? KycReviewStatus.Pending
                    : document.ReviewStatus,
                DocumentNumber = document.DocumentNumber,
                IssueDistrictId = document.IssueDistrictId,
            });
        }

        return round;
    }

    /// <summary>
    /// Marks the round submitted in one database statement, so only one request can submit it (for example from two
    /// devices at once).
    /// </summary>
    private async Task ClaimRoundAsync(ProviderApplication original, ProviderApplication round, DateTime now,
        CancellationToken ct)
    {
        var roundId = round.Id;
        var originalId = original.Id;
        var claimed = await db.Set<ProviderApplication>()
            .Where(a => a.Id == roundId && (a.Status == ApplicationStatus.Draft || a.Id != originalId))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(a => a.Status, ApplicationStatus.Submitted)
                .SetProperty(a => a.SubmittedAt, now), ct)
            .ConfigureAwait(false);
        if (claimed == 0)
        {
            throw AlreadySubmitted();
        }
    }

    /// <summary>
    /// First rounds: the provider moves to Submitted, and the experience years go to the worker profile now
    /// (until submit they are kept only in the draft).
    /// </summary>
    private async Task ApplyFirstRoundEffectsAsync(ProviderApplication application, ApplicationSnapshot snapshot,
        CancellationToken ct)
    {
        if (snapshot.Provider is { } live && application.Type is ApplicationType.Individual or ApplicationType.Company)
        {
            var provider = await db.Set<Provider>().FirstAsync(p => p.Id == live.Id, ct).ConfigureAwait(false);
            provider.Status = ProviderStatus.Submitted;
        }

        var draftYears = ApplicationDraft.ReadFrom(application).ExperienceYears;
        if (application.Type == ApplicationType.Individual && draftYears is { } years)
        {
            var worker = await db.Set<WorkerProfile>()
                .FirstAsync(w => w.UserId == application.ApplicantUserId, ct).ConfigureAwait(false);
            worker.ExperienceYears = (byte)years;
        }
    }

    /// <summary>A new ID document pauses bookings until it is reviewed; a fix to the name alone does not.</summary>
    private async Task PauseBookingForNewIdAsync(ProviderApplication application, ApplicationSnapshot snapshot,
        CancellationToken ct)
    {
        if (application.Type is not (ApplicationType.IdChange or ApplicationType.Member)
            || !snapshot.Documents.Any(d => RequiredDocuments.IdentityTypes.Contains(d.DocumentType)))
        {
            return;
        }

        var verifiedWorker = await db.Set<WorkerProfile>()
            .FirstOrDefaultAsync(w => w.UserId == application.ApplicantUserId && w.IdVerifiedAt != null, ct)
            .ConfigureAwait(false);
        if (verifiedWorker is not null)
        {
            verifiedWorker.IdChangePendingReview = true;
        }
    }

    private void RecordAgreement(long userId, string termsVersion, DateTime now) =>
        db.Set<TermsAcceptance>().Add(new TermsAcceptance
        {
            UserId = userId,
            DocumentType = TermsDocumentType.ProviderAgreement,
            DocumentVersion = termsVersion,
            ConfirmedOver18 = true,
            AcceptedAt = now,
        });
}
