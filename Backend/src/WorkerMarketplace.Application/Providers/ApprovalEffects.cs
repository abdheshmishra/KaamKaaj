using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// What approving an application changes: documents accepted, the person's ID verified, company members made
/// assignable to jobs, the provider approved with labels for the checks actually done, and a re-review's draft
/// values copied to the live rows. Nothing is saved here; the caller saves everything in one transaction.
/// </summary>
public sealed class ApprovalEffects(IAppDbContext db, IClock clock, ICurrentUser currentUser)
{
    /// <summary>
    /// Applies the effects and returns the applicant. Granted label names are added to <paramref name="badges"/>.
    /// </summary>
    internal async Task<User> ApplyAsync(ProviderApplication application, ApplicationSnapshot snapshot, DateTime now,
        List<string> badges, CancellationToken ct)
    {
        await AcceptDocumentsAsync(application.Id, ct).ConfigureAwait(false);
        var applicant = await db.Set<User>()
            .FirstAsync(u => u.Id == application.ApplicantUserId, ct).ConfigureAwait(false);
        var worker = await db.Set<WorkerProfile>()
            .FirstOrDefaultAsync(w => w.UserId == application.ApplicantUserId, ct).ConfigureAwait(false);
        var draft = ApplicationDraft.ReadFrom(application);

        if (application.Type is ApplicationType.Individual or ApplicationType.Member or ApplicationType.IdChange
            && worker is not null)
        {
            await VerifyIdentityAsync(application, worker, draft, now, ct).ConfigureAwait(false);
        }

        if (application.Type is ApplicationType.Member or ApplicationType.IdChange)
        {
            await MakeAssignableAsync(application.ApplicantUserId, ct).ConfigureAwait(false);
        }

        if (application.Type is ApplicationType.Individual or ApplicationType.Company
            && application.ProviderId is { } providerId)
        {
            var provider = await db.Set<Provider>().FirstAsync(p => p.Id == providerId, ct).ConfigureAwait(false);
            if (snapshot.IsReReview)
            {
                await ApplyCompanyDraftAsync(provider, draft, ct).ConfigureAwait(false);
            }

            ApproveProvider(provider, now);
            await GrantLabelsAsync(application.Type, provider, applicant, now, badges, ct).ConfigureAwait(false);
        }

        return applicant;
    }

    private async Task AcceptDocumentsAsync(long applicationId, CancellationToken ct)
    {
        var documents = await db.Set<KycDocument>()
            .Where(d => d.ApplicationId == applicationId && d.IsActive)
            .ToListAsync(ct).ConfigureAwait(false);
        foreach (var document in documents)
        {
            document.ReviewStatus = KycReviewStatus.Accepted;
        }
    }

    /// <summary>
    /// Marks the ID verified, which also makes the person bookable again after an ID change. For an ID change the
    /// new personal details are copied to the live profile first.
    /// </summary>
    private async Task VerifyIdentityAsync(ProviderApplication application, WorkerProfile worker, ApplicationDraft draft,
        DateTime now, CancellationToken ct)
    {
        if (application.Type == ApplicationType.IdChange && draft.Personal is { } personal)
        {
            await ApplyPersonalDraftAsync(application.ProviderId, worker, personal, ct).ConfigureAwait(false);
        }

        worker.IdVerifiedAt = now;
        worker.IdChangePendingReview = false;
    }

    private async Task ApplyPersonalDraftAsync(long? individualProviderId, WorkerProfile worker, DraftPersonal personal,
        CancellationToken ct)
    {
        worker.LegalFullName = personal.LegalFullName;
        worker.DateOfBirth = personal.DateOfBirth;
        worker.Gender = personal.Gender;
        worker.AddressText = personal.AddressText;
        worker.HomeWardId = personal.HomeWardId;
        worker.EmergencyContactName = personal.EmergencyContactName;
        worker.EmergencyContactPhone = personal.EmergencyContactPhone;
        worker.EmergencyContactRelation = personal.EmergencyContactRelation;
        if (individualProviderId is not { } providerId)
        {
            return;
        }

        var individual = await db.Set<Provider>().FirstOrDefaultAsync(p => p.Id == providerId, ct).ConfigureAwait(false);
        if (individual is not null)
        {
            individual.DisplayName = ProviderDisplayName.FromLegalName(personal.LegalFullName);
            individual.ProfilePhotoFileId = personal.PhotoFileId ?? individual.ProfilePhotoFileId;
        }
    }

    /// <summary>A verified person can be given company jobs (company admins too).</summary>
    private async Task MakeAssignableAsync(long userId, CancellationToken ct)
    {
        var membership = await db.Set<CompanyMember>()
            .FirstOrDefaultAsync(m => m.UserId == userId && m.Status == MemberStatus.Active, ct).ConfigureAwait(false);
        if (membership is not null)
        {
            membership.CanBeAssigned = true;
        }
    }

    private void ApproveProvider(Provider provider, DateTime now)
    {
        provider.Status = ProviderStatus.Approved;
        provider.ApprovedAt ??= now;
        provider.MemberSince ??= NepalCalendar.Today(clock);
        provider.ReapplyAllowedAfter = null;
    }

    /// <summary>
    /// Labels only for checks actually done: ID (and phone, if verified) for a worker, business for a company.
    /// </summary>
    private async Task GrantLabelsAsync(ApplicationType type, Provider provider, User applicant, DateTime now,
        List<string> badges, CancellationToken ct)
    {
        if (type == ApplicationType.Individual)
        {
            await GrantBadgeAsync(provider, BadgeType.IdVerified, grantedBy: null, now, badges, ct).ConfigureAwait(false);
            if (applicant.PhoneVerifiedAt is not null)
            {
                await GrantBadgeAsync(provider, BadgeType.PhoneVerified, grantedBy: null, now, badges, ct)
                    .ConfigureAwait(false);
            }

            return;
        }

        await GrantBadgeAsync(provider, BadgeType.BusinessVerified, currentUser.RequireUserId(), now, badges, ct)
            .ConfigureAwait(false);
    }

    /// <summary>Adds the label unless the provider already holds it.</summary>
    private async Task GrantBadgeAsync(Provider provider, BadgeType badge, long? grantedBy, DateTime now,
        List<string> granted,
        CancellationToken ct)
    {
        var alreadyHeld = await db.Set<ProviderBadge>()
            .AnyAsync(b => b.ProviderId == provider.Id
                           && b.Badge == badge
                           && b.CategoryId == null
                           && b.RevokedAt == null, ct)
            .ConfigureAwait(false);
        if (alreadyHeld)
        {
            return;
        }

        db.Set<ProviderBadge>().Add(new ProviderBadge
        {
            ProviderId = provider.Id,
            Badge = badge,
            CategoryId = null,
            GrantedByUserId = grantedBy,
            GrantedAt = now,
        });
        granted.Add(badge.ToString());
    }

    /// <summary>Copies an approved company re-review's draft values to the live rows.</summary>
    private async Task ApplyCompanyDraftAsync(Provider provider, ApplicationDraft draft, CancellationToken ct)
    {
        if (draft.Company is { } company)
        {
            await ApplyCompanyProfileAsync(provider, company, ct).ConfigureAwait(false);
        }

        if (draft.ServiceIds is { } servicePublicIds)
        {
            var serviceIds = await db.Set<Service>()
                .Where(s => servicePublicIds.Contains(s.PublicId))
                .Select(s => s.Id)
                .ToListAsync(ct).ConfigureAwait(false);
            await ProviderSetupWriter.ReplaceServicesAsync(db, provider.Id, serviceIds, ct).ConfigureAwait(false);
            // Saved now so the rate updates below find the newly added service rows.
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }

        await ApplyRatesAsync(provider.Id, draft.Rates ?? [], ct).ConfigureAwait(false);

        if (draft.WardIds is { } wardIds)
        {
            var current = await ProviderSetupWriter.LoadAreasAsync(db, provider.Id, ct).ConfigureAwait(false);
            ProviderSetupWriter.ReplaceAreas(db, provider.Id, current, wardIds);
        }

        if (draft.Weekly is { } weekly)
        {
            await ProviderSetupWriter.ReplaceWeeklyHoursAsync(db, provider.Id, memberUserId: null,
                WeeklyHours.ToRanges(weekly), ct).ConfigureAwait(false);
        }
    }

    private async Task ApplyCompanyProfileAsync(Provider provider, DraftCompany company, CancellationToken ct)
    {
        var profile = await db.Set<CompanyProfile>()
            .FirstOrDefaultAsync(c => c.ProviderId == provider.Id, ct).ConfigureAwait(false);
        if (profile is null)
        {
            return;
        }

        profile.LegalName = company.LegalName;
        profile.TradeName = company.TradeName;
        profile.RegistrationNo = company.RegistrationNo;
        profile.PanVatNo = company.PanVatNo;
        profile.OfficeAddressText = company.OfficeAddressText;
        profile.OfficeWardId = company.OfficeWardId;
        profile.ContactPhone = company.ContactPhone;
        profile.Email = company.Email;
        profile.RepresentativeTitle = company.RepresentativeTitle;
        provider.DisplayName = company.TradeName;
        provider.ProfilePhotoFileId = company.LogoFileId ?? provider.ProfilePhotoFileId;
    }

    private async Task ApplyRatesAsync(long providerId, Dictionary<Guid, decimal> rates, CancellationToken ct)
    {
        foreach (var (servicePublicId, rate) in rates)
        {
            var serviceId = await db.Set<Service>()
                .Where(s => s.PublicId == servicePublicId)
                .Select(s => s.Id)
                .FirstAsync(ct).ConfigureAwait(false);
            var row = await db.Set<ProviderService>()
                .FirstOrDefaultAsync(r => r.ProviderId == providerId && r.ServiceId == serviceId, ct)
                .ConfigureAwait(false);
            if (row is not null)
            {
                row.Rate = rate;
                row.RateStatus = RateStatus.Active;
            }
        }
    }
}
