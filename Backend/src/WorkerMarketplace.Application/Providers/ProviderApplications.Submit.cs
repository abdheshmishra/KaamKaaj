using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

public sealed partial class ProviderApplications
{
    /// <summary>
    /// POST /provider-applications/{id}/submit. Re-checks every step (incl. age, current price ranges, enabled areas),
    /// records the provider agreement, and queues the round for review. Resubmitting a ChangesRequested round creates a new
    /// round linked to the old one (the old round stays as history).
    /// </summary>
    public async Task<ApplicationView> SubmitAsync(Guid applicationId, SubmitApplicationRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var a = await FindOwnAsync(applicationId, ct).ConfigureAwait(false);
        if (a.Status is not (ApplicationStatus.Draft or ApplicationStatus.ChangesRequested))
        {
            throw Conflict(InvalidStateTransition, "This application was already submitted.");
        }

        var currentTerms = terms.Value.ProviderAgreementVersion;
        if (string.IsNullOrEmpty(currentTerms) || request.ProviderAgreementVersion != currentTerms)
        {
            throw new AppException(ErrorKind.Conflict, TermsVersionOutdated, "The provider agreement has changed. Please read it again.")
                .WithDetail("currentVersion", currentTerms);
        }

        var snapshot = await SnapshotAsync(a, ct).ConfigureAwait(false);
        var problems = snapshot.Problems.Where(p => p.Value.Count > 0)
            .ToDictionary(p => p.Key, p => p.Value.Select(v => v == "REJECTED_DOCUMENT" ? "MISSING" : v).ToArray());
        if (problems.Count > 0)
        {
            throw new AppException(ErrorKind.BusinessRule, ApplicationIncomplete, "Some steps still need attention.", problems);
        }

        var now = Now;
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async token =>
        {
            await using IDbContextTransaction? transaction = db.Database.CurrentTransaction is null
                ? await db.Database.BeginTransactionAsync(token).ConfigureAwait(false)
                : null;

            // Only one request can submit this round (e.g. two devices).
            var round = a;
            if (a.Status == ApplicationStatus.ChangesRequested)
            {
                round = new ProviderApplication
                {
                    Type = a.Type, ApplicantUserId = a.ApplicantUserId, ProviderId = a.ProviderId, CompanyProviderId = a.CompanyProviderId,
                    DraftJson = a.DraftJson, PreviousApplicationId = a.Id, CurrentStep = a.CurrentStep,
                };
                db.Set<ProviderApplication>().Add(round);
                await db.SaveChangesAsync(token).ConfigureAwait(false);
                foreach (var d in snapshot.Documents)
                {
                    db.Set<KycDocument>().Add(new KycDocument
                    {
                        ApplicationId = round.Id, OwnerUserId = d.OwnerUserId, DocumentType = d.DocumentType, FileId = d.FileId,
                        ReviewStatus = d.ReviewStatus == KycReviewStatus.Rejected ? KycReviewStatus.Pending : d.ReviewStatus,
                        DocumentNumber = d.DocumentNumber, IssueDistrictId = d.IssueDistrictId,
                    });
                }
            }

            var claimed = await db.Set<ProviderApplication>()
                .Where(x => x.Id == round.Id && (x.Status == ApplicationStatus.Draft || x.Id != a.Id))
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, ApplicationStatus.Submitted).SetProperty(x => x.SubmittedAtUtc, now), token)
                .ConfigureAwait(false);
            if (claimed == 0)
            {
                throw Conflict(InvalidStateTransition, "This application was already submitted.");
            }

            if (!snapshot.IsReReview)
            {
                if (snapshot.Provider is { } live && a.Type is ApplicationType.Individual or ApplicationType.Company)
                {
                    var provider = await db.Set<Provider>().FirstAsync(p => p.Id == live.Id, token).ConfigureAwait(false);
                    provider.Status = ProviderStatus.Submitted;
                }

                // First round: the experience years go to the worker profile now (no separate column during drafting).
                if (a.Type == ApplicationType.Individual && Draft(a).ExperienceYears is { } years)
                {
                    var worker = await db.Set<WorkerProfile>().FirstAsync(w => w.UserId == a.ApplicantUserId, token).ConfigureAwait(false);
                    worker.ExperienceYears = (byte)years;
                }
            }

            // A changed ID document pauses bookability until the review (UX-27); a name-only fix doesn't.
            if (a.Type is ApplicationType.IdChange or ApplicationType.Member
                && snapshot.Documents.Any(d => IdTypes.Contains(d.DocumentType))
                && await db.Set<WorkerProfile>().FirstOrDefaultAsync(w => w.UserId == a.ApplicantUserId && w.IdVerifiedAtUtc != null, token)
                    .ConfigureAwait(false) is { } verified)
            {
                verified.IdDocumentChangedPendingReview = true;
            }

            db.Set<TermsAcceptance>().Add(new TermsAcceptance
            {
                UserId = a.ApplicantUserId, DocumentType = TermsDocumentType.ProviderAgreement, DocumentVersion = currentTerms,
                AgeConfirmed18 = true, AcceptedAtUtc = now,
            });
            audit.Add("kyc.submit", "ProviderApplication", round.PublicId.ToString(), Me, Actor,
                after: new { type = a.Type.ToString(), resubmission = round.Id != a.Id });
            await db.SaveChangesAsync(token).ConfigureAwait(false);
            if (transaction is not null)
            {
                await transaction.CommitAsync(token).ConfigureAwait(false);
            }

            await db.Entry(round).ReloadAsync(token).ConfigureAwait(false);
            return await ViewAsync(round, token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }
}
