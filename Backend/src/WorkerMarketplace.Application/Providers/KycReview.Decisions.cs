using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

public sealed partial class KycReview
{
    /// <summary>Takes a submitted application. Two reviewers at once: one wins, the other gets 409 with who has it.</summary>
    public async Task<StartReviewResult> StartReviewAsync(Guid applicationId, CancellationToken ct)
    {
        var a = await FindAsync(applicationId, ct).ConfigureAwait(false);
        var now = Now;
        var me = Me;
        var taken = await db.Set<ProviderApplication>()
            .Where(x => x.Id == a.Id && x.Status == ApplicationStatus.Submitted)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, ApplicationStatus.UnderReview)
                .SetProperty(x => x.ReviewStartedAtUtc, now).SetProperty(x => x.ReviewedByUserId, me), ct).ConfigureAwait(false);
        if (taken == 0)
        {
            await db.Entry(a).ReloadAsync(ct).ConfigureAwait(false);
            var holder = a.ReviewedByUserId is { } rid
                ? await db.Set<User>().Where(u => u.Id == rid).Select(u => u.FullName).FirstOrDefaultAsync(ct).ConfigureAwait(false)
                : null;
            throw WrongState(a, holder);
        }

        if (await FirstRoundProviderAsync(a, ct).ConfigureAwait(false) is { } provider)
        {
            provider.Status = ProviderStatus.UnderReview;
        }

        audit.Add("kyc.start-review", "ProviderApplication", a.PublicId.ToString(), me, Actor);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        var name = await db.Set<User>().Where(u => u.Id == me).Select(u => new PersonRef(u.PublicId, u.FullName)).FirstAsync(ct).ConfigureAwait(false);
        return new StartReviewResult(a.PublicId, ApplicationStatus.UnderReview, name, AllowedActions(ApplicationStatus.UnderReview));
    }

    /// <summary>Appends a checklist result (aid only; decisions are not blocked by it).</summary>
    public async Task<CheckResult> RecordCheckAsync(Guid applicationId, CheckRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var a = await FindAsync(applicationId, ct).ConfigureAwait(false);
        if (a.Status != ApplicationStatus.UnderReview)
        {
            throw WrongState(a);
        }

        var now = Now;
        db.Set<ApplicationCheck>().Add(new ApplicationCheck
        {
            ApplicationId = a.Id, CheckCode = request.CheckCode!, Passed = request.Passed!.Value, CheckedByUserId = Me,
            CheckedAtUtc = now, Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
        });
        audit.Add("kyc.check", "ProviderApplication", a.PublicId.ToString(), Me, Actor, after: new { request.CheckCode, request.Passed });
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return new CheckResult(request.CheckCode!, request.Passed!.Value, now);
    }

    /// <summary>
    /// Approve: documents complete, applicant 18+, then the effects per type (D-013, FR-TRS-001, FR-COM-016, UX-27, T-06):
    /// provider Approved with labels for the checks done, ID verified, company members assignable, re-review drafts copied live.
    /// </summary>
    public async Task<ApproveResult> ApproveAsync(Guid applicationId, ApproveRequest request, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var a = await FindAsync(applicationId, ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(a.RowVersion));
        if (a.Status != ApplicationStatus.UnderReview)
        {
            throw WrongState(a);
        }

        var s = await applications.SnapshotAsync(a, ct).ConfigureAwait(false);
        var missing = MissingSlots(a.Type, s.Documents);
        if (missing.Count > 0)
        {
            throw new AppException(ErrorKind.BusinessRule, DocumentsMissing, "Required documents are missing.",
                new Dictionary<string, string[]> { ["documents"] = [.. missing] });
        }

        if (a.Type != ApplicationType.Company && (s.Personal is null || Age(s.Personal.DateOfBirth) < 18))
        {
            throw new AppException(ErrorKind.BusinessRule, ApplicantUnder18, "Providers must be 18 or older (D-025).");
        }

        var now = Now;
        var badges = new List<string>();
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await BeginAsync(token).ConfigureAwait(false);
            a.Status = ApplicationStatus.Approved;
            a.ReviewedAtUtc = now;
            a.ReviewedByUserId = Me;
            a.DecisionNote = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
            foreach (var document in await db.Set<KycDocument>().Where(d => d.ApplicationId == a.Id && d.IsActive).ToListAsync(token).ConfigureAwait(false))
            {
                document.ReviewStatus = KycReviewStatus.Accepted;
            }

            var applicant = await db.Set<User>().FirstAsync(u => u.Id == a.ApplicantUserId, token).ConfigureAwait(false);
            var worker = await db.Set<WorkerProfile>().FirstOrDefaultAsync(w => w.UserId == a.ApplicantUserId, token).ConfigureAwait(false);
            var draft = ProviderApplications.Draft(a);

            if (a.Type is ApplicationType.Individual or ApplicationType.Member or ApplicationType.IdChange && worker is not null)
            {
                if (a.Type == ApplicationType.IdChange && draft.Personal is { } p)
                {
                    worker!.LegalFullName = p.LegalFullName;
                    worker.DateOfBirth = p.DateOfBirth;
                    worker.Gender = p.Gender;
                    worker.AddressText = p.AddressText;
                    worker.HomeWardId = p.HomeWardId;
                    worker.EmergencyContactName = p.EmergencyContactName;
                    worker.EmergencyContactPhone = p.EmergencyContactPhone;
                    worker.EmergencyContactRelation = p.EmergencyContactRelation;
                    if (a.ProviderId is { } own && await db.Set<Provider>().FirstOrDefaultAsync(x => x.Id == own, token).ConfigureAwait(false) is { } individual)
                    {
                        individual.DisplayName = ProviderApplications.PublicName(p.LegalFullName);
                        individual.ProfilePhotoFileId = p.PhotoFileId ?? individual.ProfilePhotoFileId;
                    }
                }

                worker!.IdVerifiedAtUtc = now;
                worker.IdDocumentChangedPendingReview = false; // bookable again (UX-27)
            }

            if (a.Type is ApplicationType.Member or ApplicationType.IdChange)
            {
                // A verified person can be given company jobs (company admins too, FR-COM-016).
                if (await db.Set<CompanyMember>().FirstOrDefaultAsync(m => m.UserId == a.ApplicantUserId && m.Status == MemberStatus.Active, token)
                        .ConfigureAwait(false) is { } membership)
                {
                    membership.CanBeAssigned = true;
                }
            }

            if (a.Type is ApplicationType.Individual or ApplicationType.Company && a.ProviderId is { } providerId)
            {
                var provider = await db.Set<Provider>().FirstAsync(x => x.Id == providerId, token).ConfigureAwait(false);
                if (s.IsReReview)
                {
                    await ApplyCompanyDraftAsync(provider, draft, token).ConfigureAwait(false);
                }

                provider.Status = ProviderStatus.Approved;
                provider.ApprovedAtUtc ??= now;
                provider.MemberSince ??= TodayInNepal;
                provider.ReapplyAllowedAfterUtc = null;

                // Labels only for checks actually done (FR-TRS-001).
                if (a.Type == ApplicationType.Individual)
                {
                    await GrantAsync(provider, BadgeType.IdVerified, null, null, now, badges, token).ConfigureAwait(false);
                    if (applicant.PhoneVerifiedAtUtc is not null)
                    {
                        await GrantAsync(provider, BadgeType.PhoneVerified, null, null, now, badges, token).ConfigureAwait(false);
                    }
                }
                else
                {
                    await GrantAsync(provider, BadgeType.BusinessVerified, null, Me, now, badges, token).ConfigureAwait(false);
                }
            }

            a.DraftJson = null; // drafts are now live (T-06)
            audit.Add("kyc.approve", "ProviderApplication", a.PublicId.ToString(), Me, Actor,
                after: new { type = a.Type.ToString(), badges }, note: a.DecisionNote);
            await SaveAsync(token).ConfigureAwait(false);
            if (transaction is not null)
            {
                await transaction.CommitAsync(token).ConfigureAwait(false);
            }

            accessNotifier.Changed(applicant.PublicId);
        }, ct).ConfigureAwait(false);

        return new ApproveResult(a.PublicId, ApplicationStatus.Approved, badges);
    }

    /// <summary>Reject: the applicant may apply again after the waiting period (first rounds); a re-review's draft is dropped.</summary>
    public async Task<DecisionResult> RejectAsync(Guid applicationId, DecisionRequest request, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (a, reReview) = await OpenDecisionAsync(applicationId, ifMatch, ct).ConfigureAwait(false);
        var now = Now;
        a.Status = ApplicationStatus.Rejected;
        a.DecisionNote = request.Reason!.Text!.Trim();
        a.ReviewedAtUtc = now;
        a.ReviewedByUserId = Me;
        DateTime? reapply = null;
        if (!reReview && await FirstRoundProviderAsync(a, ct).ConfigureAwait(false) is { } provider)
        {
            provider.Status = ProviderStatus.Rejected;
            provider.ReapplyAllowedAfterUtc = reapply = now.AddDays(options.Value.ReapplyDays);
        }

        if (reReview)
        {
            a.DraftJson = null; // the verified data stays as it was (T-06)
        }

        // A rejected ID change: the old verified ID stays in force, so the person is bookable again.
        if (a.Type is ApplicationType.IdChange or ApplicationType.Member
            && await db.Set<WorkerProfile>().FirstOrDefaultAsync(w => w.UserId == a.ApplicantUserId, ct).ConfigureAwait(false) is { } worker)
        {
            worker.IdDocumentChangedPendingReview = false;
        }

        audit.Add("kyc.reject", "ProviderApplication", a.PublicId.ToString(), Me, Actor, after: new { reasonCode = request.Reason.Code }, note: a.DecisionNote);
        await SaveAsync(ct).ConfigureAwait(false);
        await NotifyApplicantAsync(a, ct).ConfigureAwait(false);
        return new DecisionResult(ApplicationStatus.Rejected, reapply);
    }

    /// <summary>Ask the applicant to fix something; their resubmission becomes a new round.</summary>
    public async Task<DecisionResult> RequestChangesAsync(Guid applicationId, DecisionRequest request, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (a, reReview) = await OpenDecisionAsync(applicationId, ifMatch, ct).ConfigureAwait(false);
        a.Status = ApplicationStatus.ChangesRequested;
        a.DecisionNote = request.Reason!.Text!.Trim();
        a.ReviewedAtUtc = Now;
        a.ReviewedByUserId = Me;
        if (!reReview && await FirstRoundProviderAsync(a, ct).ConfigureAwait(false) is { } provider)
        {
            provider.Status = ProviderStatus.ChangesRequested;
        }

        audit.Add("kyc.request-changes", "ProviderApplication", a.PublicId.ToString(), Me, Actor, after: new { reasonCode = request.Reason.Code }, note: a.DecisionNote);
        await SaveAsync(ct).ConfigureAwait(false);
        await NotifyApplicantAsync(a, ct).ConfigureAwait(false);
        return new DecisionResult(ApplicationStatus.ChangesRequested, null);
    }

    // ---------- badges ----------

    /// <summary>Records a skill check for one category; "Skill checked" is granted only when passed (FR-TRS-001, Q-36).</summary>
    public async Task<BadgeResult> RecordSkillCheckAsync(Guid providerId, BadgeRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var provider = await db.Set<Provider>().FirstOrDefaultAsync(p => p.PublicId == providerId, ct).ConfigureAwait(false)
                       ?? throw AppException.NotFound();
        if (provider.Status != ProviderStatus.Approved)
        {
            throw new AppException(ErrorKind.Conflict, ErrorCodes.ProviderNotApproved, "Only approved providers can get a skill check.");
        }

        var category = await db.Set<ServiceCategory>().AsNoTracking().FirstOrDefaultAsync(c => c.PublicId == request.CategoryId, ct).ConfigureAwait(false)
                       ?? throw new AppException(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, "Unknown category.",
                           new Dictionary<string, string[]> { ["categoryId"] = ["INVALID_FORMAT"] });
        if (request.CheckedOn > TodayInNepal)
        {
            throw new AppException(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, "The check date can't be in the future.",
                new Dictionary<string, string[]> { ["checkedOn"] = ["DATE_IN_PAST"] });
        }

        var passed = request.Outcome == "Passed";
        if (passed && await db.Set<ProviderBadge>().AnyAsync(b => b.ProviderId == provider.Id && b.Badge == BadgeType.SkillChecked
                && b.CategoryId == category.Id && b.RevokedAtUtc == null, ct).ConfigureAwait(false))
        {
            throw new AppException(ErrorKind.Conflict, ErrorCodes.AlreadyInState, "This provider already has the skill label for this category.");
        }

        // Every outcome is kept as a check row on the provider's latest approved application (failed checks too).
        var latestApproved = await db.Set<ProviderApplication>().AsNoTracking()
            .Where(x => x.ProviderId == provider.Id && x.Status == ApplicationStatus.Approved).OrderByDescending(x => x.Id)
            .Select(x => (long?)x.Id).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        var now = Now;
        if (latestApproved is { } appId)
        {
            db.Set<ApplicationCheck>().Add(new ApplicationCheck
            {
                ApplicationId = appId, CheckCode = "skill-check:" + category.Id, Passed = passed, CheckedByUserId = Me, CheckedAtUtc = now,
                Note = $"{request.CheckType} on {request.CheckedOn:yyyy-MM-dd}" + (string.IsNullOrWhiteSpace(request.EvidenceNote) ? "" : ": " + request.EvidenceNote.Trim()),
            });
        }

        ProviderBadge? badge = null;
        if (passed)
        {
            badge = new ProviderBadge
            {
                ProviderId = provider.Id, Badge = BadgeType.SkillChecked, CategoryId = category.Id, GrantedByUserId = Me, GrantedAtUtc = now,
                EvidenceNote = request.EvidenceNote?.Trim(),
            };
            db.Set<ProviderBadge>().Add(badge);
        }

        audit.Add(passed ? "badge.grant" : "skill-check.not-passed", "Provider", provider.PublicId.ToString(), Me, Actor,
            after: new { badge = "SkillChecked", category = category.NameEn, request.CheckType });
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return new BadgeResult(badge?.PublicId, passed ? "SkillChecked" : null, category.NameEn, badge?.GrantedAtUtc, passed, true);
    }

    /// <summary>Removes any label with a reason (FR-TRS-009). The provider's status is not changed.</summary>
    public async Task<RevokeBadgeResult> RevokeBadgeAsync(Guid providerId, Guid badgeId, RevokeBadgeRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var badge = await (from b in db.Set<ProviderBadge>()
                           join p in db.Set<Provider>() on b.ProviderId equals p.Id
                           where b.PublicId == badgeId && p.PublicId == providerId
                           select b).FirstOrDefaultAsync(ct).ConfigureAwait(false) ?? throw AppException.NotFound();
        if (badge.RevokedAtUtc is not null)
        {
            throw new AppException(ErrorKind.Conflict, ErrorCodes.AlreadyInState, "This label was already removed.");
        }

        badge.RevokedAtUtc = Now;
        badge.RevokedByUserId = Me;
        audit.Add("badge.revoke", "Provider", providerId.ToString(), Me, Actor, after: new { badge = badge.Badge.ToString() }, note: request.Reason!.Text);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return new RevokeBadgeResult(badge.PublicId, badge.Badge, badge.RevokedAtUtc.Value);
    }

    // ---------- helpers ----------

    private async Task<(ProviderApplication Application, bool ReReview)> OpenDecisionAsync(Guid applicationId, string? ifMatch, CancellationToken ct)
    {
        var a = await FindAsync(applicationId, ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(a.RowVersion));
        if (a.Status != ApplicationStatus.UnderReview)
        {
            throw WrongState(a);
        }

        var reReview = a.Type == ApplicationType.IdChange
                       || (a.Type == ApplicationType.Company && a.ProviderId is { } pid
                           && await db.Set<Provider>().AnyAsync(p => p.Id == pid && p.ApprovedAtUtc != null, ct).ConfigureAwait(false));
        return (a, reReview);
    }

    /// <summary>The individual/company provider whose status follows this round (first rounds only, never an approved one).</summary>
    private async Task<Provider?> FirstRoundProviderAsync(ProviderApplication a, CancellationToken ct) =>
        a.Type is ApplicationType.Individual or ApplicationType.Company && a.ProviderId is { } pid
            ? await db.Set<Provider>().FirstOrDefaultAsync(p => p.Id == pid && p.ApprovedAtUtc == null, ct).ConfigureAwait(false)
            : null;

    private async Task GrantAsync(Provider provider, BadgeType badge, int? categoryId, long? grantedBy, DateTime now, List<string> granted, CancellationToken ct)
    {
        if (!await db.Set<ProviderBadge>().AnyAsync(b => b.ProviderId == provider.Id && b.Badge == badge && b.CategoryId == categoryId && b.RevokedAtUtc == null, ct)
                .ConfigureAwait(false))
        {
            db.Set<ProviderBadge>().Add(new ProviderBadge
            {
                ProviderId = provider.Id, Badge = badge, CategoryId = categoryId, GrantedByUserId = grantedBy, GrantedAtUtc = now,
            });
            granted.Add(badge.ToString());
        }
    }

    /// <summary>Copies an approved company re-review's draft to the live rows (T-06).</summary>
    private async Task ApplyCompanyDraftAsync(Provider provider, ProviderApplications.DraftData draft, CancellationToken ct)
    {
        if (draft.Company is { } c && await db.Set<CompanyProfile>().FirstOrDefaultAsync(x => x.ProviderId == provider.Id, ct).ConfigureAwait(false) is { } profile)
        {
            profile.LegalName = c.LegalName;
            profile.TradeName = c.TradeName;
            profile.RegistrationNo = c.RegistrationNo;
            profile.PanVatNo = c.PanVatNo;
            profile.OfficeAddressText = c.OfficeAddressText;
            profile.OfficeWardId = c.OfficeWardId;
            profile.ContactPhone = c.ContactPhone;
            profile.Email = c.Email;
            profile.RepresentativeTitle = c.RepresentativeTitle;
            provider.DisplayName = c.TradeName;
            provider.ProfilePhotoFileId = c.LogoFileId ?? provider.ProfilePhotoFileId;
        }

        if (draft.ServiceIds is { } serviceIds)
        {
            var services = await db.Set<Service>().Where(s => serviceIds.Contains(s.PublicId)).ToListAsync(ct).ConfigureAwait(false);
            var rows = await db.Set<ProviderService>().Where(s => s.ProviderId == provider.Id).ToListAsync(ct).ConfigureAwait(false);
            foreach (var row in rows)
            {
                row.IsActive = services.Any(s => s.Id == row.ServiceId);
            }

            foreach (var s in services.Where(s => rows.All(r => r.ServiceId != s.Id)))
            {
                db.Set<ProviderService>().Add(new ProviderService { ProviderId = provider.Id, ServiceId = s.Id, IsActive = true });
            }

            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }

        foreach (var (servicePublicId, rate) in draft.Rates ?? [])
        {
            var serviceId = await db.Set<Service>().Where(s => s.PublicId == servicePublicId).Select(s => s.Id).FirstAsync(ct).ConfigureAwait(false);
            if (await db.Set<ProviderService>().FirstOrDefaultAsync(r => r.ProviderId == provider.Id && r.ServiceId == serviceId, ct).ConfigureAwait(false) is { } row)
            {
                row.Rate = rate;
                row.RateStatus = RateStatus.Active;
            }
        }

        if (draft.WardIds is { } wardIds)
        {
            var current = await db.Set<ProviderServiceArea>().Where(w => w.ProviderId == provider.Id).ToListAsync(ct).ConfigureAwait(false);
            foreach (var row in current)
            {
                row.IsActive = wardIds.Contains(row.WardId);
            }

            foreach (var id in wardIds.Where(id => current.All(c => c.WardId != id)))
            {
                db.Set<ProviderServiceArea>().Add(new ProviderServiceArea { ProviderId = provider.Id, WardId = id });
            }
        }

        if (draft.Weekly is { } weekly)
        {
            foreach (var old in await db.Set<AvailabilityRule>().Where(r => r.ProviderId == provider.Id && r.MemberUserId == null && r.IsActive)
                         .ToListAsync(ct).ConfigureAwait(false))
            {
                old.IsActive = false;
            }

            foreach (var day in weekly)
            {
                foreach (var range in day.Ranges)
                {
                    db.Set<AvailabilityRule>().Add(new AvailabilityRule
                    {
                        ProviderId = provider.Id, DayOfWeek = (byte)day.DayOfWeek,
                        StartLocalTime = TimeOnly.Parse(range.Start, System.Globalization.CultureInfo.InvariantCulture),
                        EndLocalTime = TimeOnly.Parse(range.End, System.Globalization.CultureInfo.InvariantCulture),
                    });
                }
            }
        }
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Concurrency.Changed();
        }
    }

    /// <summary>The applicant's cached access facts may change with a decision (roles/approval).</summary>
    private async Task NotifyApplicantAsync(ProviderApplication a, CancellationToken ct)
    {
        var publicId = await db.Set<User>().Where(u => u.Id == a.ApplicantUserId).Select(u => u.PublicId).FirstAsync(ct).ConfigureAwait(false);
        accessNotifier.Changed(publicId);
    }
}
