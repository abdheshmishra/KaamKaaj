using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>Staff-given provider labels: skill checks per category, and removing any label.</summary>
public sealed class ProviderBadgeService(IAppDbContext db, IClock clock, ICurrentUser currentUser, AuditTrail audit)
{
    /// <summary>
    /// Records a skill check for one category. Every outcome is kept; the "Skill checked" label is granted only when
    /// the check was passed.
    /// </summary>
    public async Task<BadgeResult> RecordSkillCheckAsync(Guid providerId, BadgeRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var provider = await FindApprovedProviderAsync(providerId, ct).ConfigureAwait(false);
        var category = await db.Set<ServiceCategory>().AsNoTracking()
                           .FirstOrDefaultAsync(c => c.PublicId == request.CategoryId, ct).ConfigureAwait(false)
                       ?? throw ProviderErrors.Field("categoryId", "INVALID_FORMAT", "Unknown category.");
        if (request.CheckedOn > NepalCalendar.Today(clock))
        {
            throw ProviderErrors.Field("checkedOn", "DATE_IN_PAST", "The check date can't be in the future.");
        }

        var passed = request.Outcome == "Passed";
        if (passed && await HasSkillLabelAsync(provider.Id, category.Id, ct).ConfigureAwait(false))
        {
            throw new AppException(ErrorKind.Conflict, ErrorCodes.AlreadyInState,
                "This provider already has the skill label for this category.");
        }

        var now = clock.UtcNow.UtcDateTime;
        await RecordCheckAsync(provider.Id, category.Id, request, passed, now, ct).ConfigureAwait(false);
        var badge = passed ? GrantSkillLabel(provider.Id, category.Id, request.EvidenceNote, now) : null;

        audit.Add(passed ? "badge.grant" : "skill-check.not-passed", "Provider", provider.PublicId.ToString(),
            currentUser.RequireUserId(), currentUser.StaffRole(),
            after: new { badge = "SkillChecked", category = category.NameEn, request.CheckType });
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return new BadgeResult(badge?.PublicId, passed ? "SkillChecked" : null, category.NameEn, badge?.GrantedAt, passed,
            CheckRecorded: true);
    }

    /// <summary>Removes any label, with a reason. The provider's status is not changed.</summary>
    public async Task<RevokeBadgeResult> RevokeBadgeAsync(Guid providerId, Guid badgeId, RevokeBadgeRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var badge = await (from providerBadge in db.Set<ProviderBadge>()
                           join provider in db.Set<Provider>() on providerBadge.ProviderId equals provider.Id
                           where providerBadge.PublicId == badgeId && provider.PublicId == providerId
                           select providerBadge)
                        .FirstOrDefaultAsync(ct).ConfigureAwait(false)
                    ?? throw AppException.NotFound();
        if (badge.RevokedAt is not null)
        {
            throw new AppException(ErrorKind.Conflict, ErrorCodes.AlreadyInState, "This label was already removed.");
        }

        badge.RevokedAt = clock.UtcNow.UtcDateTime;
        badge.RevokedByUserId = currentUser.RequireUserId();
        audit.Add("badge.revoke", "Provider", providerId.ToString(), currentUser.RequireUserId(), currentUser.StaffRole(),
            after: new { badge = badge.Badge.ToString() }, note: request.Reason!.Text);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return new RevokeBadgeResult(badge.PublicId, badge.Badge, badge.RevokedAt.Value);
    }

    private async Task<Provider> FindApprovedProviderAsync(Guid providerId, CancellationToken ct)
    {
        var provider = await db.Set<Provider>()
                           .FirstOrDefaultAsync(p => p.PublicId == providerId, ct).ConfigureAwait(false)
                       ?? throw AppException.NotFound();
        if (provider.Status != ProviderStatus.Approved)
        {
            throw new AppException(ErrorKind.Conflict, ErrorCodes.ProviderNotApproved,
                "Only approved providers can get a skill check.");
        }

        return provider;
    }

    private Task<bool> HasSkillLabelAsync(long providerId, int categoryId, CancellationToken ct) =>
        db.Set<ProviderBadge>().AnyAsync(b => b.ProviderId == providerId
                                              && b.Badge == BadgeType.SkillChecked
                                              && b.CategoryId == categoryId
                                              && b.RevokedAt == null, ct);

    /// <summary>
    /// Keeps the outcome (failed checks too) as a check row on the provider's latest approved application.
    /// </summary>
    private async Task RecordCheckAsync(long providerId, int categoryId, BadgeRequest request, bool passed, DateTime now,
        CancellationToken ct)
    {
        var latestApprovedId = await db.Set<ProviderApplication>().AsNoTracking()
            .Where(a => a.ProviderId == providerId && a.Status == ApplicationStatus.Approved)
            .OrderByDescending(a => a.Id)
            .Select(a => (long?)a.Id)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (latestApprovedId is not { } applicationId)
        {
            return;
        }

        var evidence = string.IsNullOrWhiteSpace(request.EvidenceNote) ? "" : ": " + request.EvidenceNote.Trim();
        db.Set<ApplicationCheck>().Add(new ApplicationCheck
        {
            ApplicationId = applicationId,
            CheckCode = "skill-check:" + categoryId,
            Passed = passed,
            CheckedByUserId = currentUser.RequireUserId(),
            CheckedAt = now,
            Note = $"{request.CheckType} on {request.CheckedOn:yyyy-MM-dd}" + evidence,
        });
    }

    private ProviderBadge GrantSkillLabel(long providerId, int categoryId, string? evidenceNote, DateTime now)
    {
        var badge = new ProviderBadge
        {
            ProviderId = providerId,
            Badge = BadgeType.SkillChecked,
            CategoryId = categoryId,
            GrantedByUserId = currentUser.RequireUserId(),
            GrantedAt = now,
            EvidenceNote = evidenceNote?.Trim(),
        };
        db.Set<ProviderBadge>().Add(badge);
        return badge;
    }
}
