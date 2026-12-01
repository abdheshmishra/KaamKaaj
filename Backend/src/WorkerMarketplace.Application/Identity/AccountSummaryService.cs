using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>GET /auth/me: who the signed-in user is and what they can do.</summary>
public sealed class AccountSummaryService(IAppDbContext db)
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
        var ageConfirmed = await db.Set<TermsAcceptance>().AsNoTracking()
            .AnyAsync(t => t.UserId == userId && t.ConfirmedOver18, cancellationToken)
            .ConfigureAwait(false);
        var permissions = user.IsStaff
            ? await db.StaffPermissionCodesAsync(userId, cancellationToken).ConfigureAwait(false)
            : [];

        var terms = new TermsStatus(AcceptanceRequired: !user.IsStaff && !ageConfirmed, AgeConfirmed18: ageConfirmed);
        return new MeResponse(
            user.PublicId,
            user.PhoneNumber,
            user.FullName,
            user.PreferredLanguage,
            user.Status,
            user.IsStaff,
            AccountRules.IsProfileComplete(user),
            terms,
            Restriction: null,
            roles.Select(role => new RoleSummary(role)).ToList(),
            session.ActiveRoleId,
            Outstanding: [],
            DeletionBlockers: [],
            CanRequestDeletion: false,
            permissions,
            user.MustChangePassword);
    }
}
