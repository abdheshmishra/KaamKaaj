using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Identity;

/// <summary>GET /auth/me: who the signed-in user is and what they can do.</summary>
public sealed class AccountSummaryService(IAppDbContext db, AccountActivation activation)
{
    public async Task<MeResponse> GetMeAsync(long userId, Guid sessionPublicId, CancellationToken cancellationToken)
    {
        var user = await db.Set<User>().AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            .ConfigureAwait(false) ?? throw IdentityErrors.SignInRequired();
        var session = await db.Set<UserSession>().AsNoTracking()
            .FirstOrDefaultAsync(s => s.PublicId == sessionPublicId && s.UserId == userId, cancellationToken)
            .ConfigureAwait(false) ?? throw IdentityErrors.SignInRequired();
        var roles = await db.ActiveRolesAsync(userId, cancellationToken).ConfigureAwait(false);
        var ageConfirmed = await activation.HasConfirmedAgeAsync(userId, cancellationToken).ConfigureAwait(false);
        var termsAccepted = user.IsStaff
                            || await activation.HasAcceptedCurrentTermsAsync(userId, cancellationToken)
                                .ConfigureAwait(false);
        var permissions = user.IsStaff
            ? await db.StaffPermissionCodesAsync(userId, cancellationToken).ConfigureAwait(false)
            : [];

        var terms = new TermsStatus(activation.RequiredVersions, AcceptanceRequired: !termsAccepted, ageConfirmed);
        return new MeResponse(
            user.PublicId,
            user.PhoneNumber,
            user.FullName,
            user.PreferredLanguage,
            user.Status,
            user.IsStaff,
            AccountRules.IsProfileComplete(user),
            terms,
            await RestrictionAsync(user, cancellationToken).ConfigureAwait(false),
            roles.Select(role => new RoleSummary(role)).ToList(),
            session.ActiveRoleId,
            Outstanding: [],
            DeletionBlockers: [],
            CanRequestDeletion: false,
            permissions,
            user.MustChangePassword);
    }

    /// <summary>
    /// A-06: the current restriction or suspension as the person may see it — the reason's label from the reason list
    /// in their language (the admin's note stays internal, FR-TRS-002), when it started and when it ends.
    /// </summary>
    private async Task<MeRestriction?> RestrictionAsync(User user, CancellationToken ct)
    {
        if (user.Status is not (UserStatus.Restricted or UserStatus.Suspended))
        {
            return null;
        }

        var current = await (from r in db.Set<AccountRestriction>().AsNoTracking()
                             join code in db.Set<ReasonCode>().AsNoTracking() on r.ReasonCodeId equals code.Id
                             where r.UserId == user.Id && r.LiftedAt == null
                             orderby r.StartsAt descending
                             select new { code.LabelEn, code.LabelNe, r.StartsAt, r.EndsAt })
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (current is null)
        {
            return null;
        }

        var reason = user.PreferredLanguage == "ne" && !string.IsNullOrWhiteSpace(current.LabelNe) ? current.LabelNe : current.LabelEn;
        return new MeRestriction(reason, DateTime.SpecifyKind(current.StartsAt, DateTimeKind.Utc),
            current.EndsAt is { } ends ? DateTime.SpecifyKind(ends, DateTimeKind.Utc) : null);
    }
}
