using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Core.Identity;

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
