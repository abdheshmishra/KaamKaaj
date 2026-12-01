using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Companies.Contracts;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Companies;

/// <summary>
/// The invited person's side: see what the link is about, and join the company — from the SMS link, or from the
/// banner in the app when they are already signed in with the invited number.
/// </summary>
public sealed class InvitationAcceptanceService(
    IAppDbContext db,
    IClock clock,
    ICurrentUser currentUser,
    IUserAccessNotifier accessNotifier,
    FileService files,
    AuditTrail audit)
{
    /// <summary>
    /// What the link shows. Anyone with the link may look; a signed-in user must be the invited number. Company
    /// details are shown only while the invitation is pending.
    /// </summary>
    public async Task<InvitationPreview> PreviewAsync(string token, CancellationToken ct)
    {
        var invitation = await FindByTokenAsync(token, ct).ConfigureAwait(false);
        if (currentUser.UserId is { } userId)
        {
            await EnsureInvitedNumberAsync(invitation, userId, ct).ConfigureAwait(false);
        }

        await StoreExpiryIfDueAsync(invitation, ct).ConfigureAwait(false);
        if (invitation.Status != InvitationStatus.Pending)
        {
            return new InvitationPreview(invitation.Status, null, null, null, null, null);
        }

        var company = await db.Set<Provider>().AsNoTracking()
            .FirstAsync(p => p.Id == invitation.CompanyProviderId, ct).ConfigureAwait(false);
        var logo = await db.FindCleanFileAsync(company.ProfilePhotoFileId, ct).ConfigureAwait(false);
        var badges = await db.ActiveBadgesAsync(company.Id, ct).ConfigureAwait(false);
        return new InvitationPreview(invitation.Status, company.DisplayName, logo is null ? null : files.Link(logo),
            badges.Select(b => b.Badge).ToList(), invitation.CreatedAt, invitation.ExpiresAt);
    }

    /// <summary>Joins the company from the SMS link. The signed-in user must be the invited number.</summary>
    public async Task<AcceptedInvitation> AcceptByTokenAsync(string token, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var invitation = await FindByTokenAsync(token, ct).ConfigureAwait(false);
        var user = await EnsureInvitedNumberAsync(invitation, userId, ct).ConfigureAwait(false);
        return await AcceptAsync(invitation, user, "Link", ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Joins the company from the app. Invitations for other numbers are answered "not found", so this never
    /// reveals invitations sent to someone else.
    /// </summary>
    public async Task<AcceptedInvitation> AcceptInAppAsync(Guid invitationId, CancellationToken ct)
    {
        var user = await db.Set<User>().FirstAsync(u => u.Id == currentUser.RequireUserId(), ct)
            .ConfigureAwait(false);
        var invitation = await db.Set<CompanyInvitation>()
                             .FirstOrDefaultAsync(i => i.PublicId == invitationId && i.PhoneNumber == user.PhoneNumber, ct)
                             .ConfigureAwait(false)
                         ?? throw AppException.NotFound();
        return await AcceptAsync(invitation, user, "InApp", ct).ConfigureAwait(false);
    }

    /// <summary>The newest pending invitation for the signed-in user's phone, for the banner in the app.</summary>
    public async Task<PendingInvitationRef?> FindPendingForMeAsync(CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var now = clock.UtcNow.UtcDateTime;
        return await (from user in db.Set<User>().AsNoTracking()
                      join invitation in db.Set<CompanyInvitation>().AsNoTracking()
                          on user.PhoneNumber equals invitation.PhoneNumber
                      join company in db.Set<Provider>().AsNoTracking() on invitation.CompanyProviderId equals company.Id
                      where user.Id == userId
                            && invitation.Status == InvitationStatus.Pending
                            && invitation.ExpiresAt > now
                      orderby invitation.Id descending
                      select new PendingInvitationRef(invitation.PublicId, company.DisplayName, invitation.ExpiresAt))
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates the membership (not assignable to jobs until the person's ID is checked), gives the company member
    /// role and opens the ID check for them to fill in.
    /// </summary>
    private async Task<AcceptedInvitation> AcceptAsync(CompanyInvitation invitation, User user, string channel,
        CancellationToken ct)
    {
        await StoreExpiryIfDueAsync(invitation, ct).ConfigureAwait(false);
        if (invitation.Status != InvitationStatus.Pending)
        {
            throw CompanyErrors.NotPending();
        }

        await EnsureNoOtherProviderIdentityAsync(user.Id, ct).ConfigureAwait(false);
        var company = await db.Set<Provider>()
            .FirstAsync(p => p.Id == invitation.CompanyProviderId, ct).ConfigureAwait(false);
        var worker = await db.Set<WorkerProfile>().AsNoTracking()
            .FirstOrDefaultAsync(w => w.UserId == user.Id, ct).ConfigureAwait(false);
        var idAlreadyVerified = worker is { IdVerifiedAt: not null, IdChangePendingReview: false };

        var now = clock.UtcNow.UtcDateTime;
        invitation.Status = InvitationStatus.Accepted;
        invitation.AcceptedByUserId = user.Id;
        invitation.AcceptedAt = now;
        var membership = new CompanyMember
        {
            CompanyProviderId = company.Id,
            UserId = user.Id,
            MemberRole = MemberRole.Member,
            Status = MemberStatus.Active,
            JoinedAt = now,
            IsOnDuty = false,
            CanBeAssigned = idAlreadyVerified,
        };
        db.Set<CompanyMember>().Add(membership);
        await db.GrantRoleAsync(user.Id, RoleId.CompanyMember, now, ct).ConfigureAwait(false);
        var idCheck = idAlreadyVerified
            ? null
            : await OpenIdCheckAsync(user.Id, company.Id, ct).ConfigureAwait(false);
        audit.Add("company.member-joined", "CompanyMember", membership.PublicId.ToString(), user.Id,
            currentUser.Role ?? nameof(RoleId.Customer), after: new { Channel = channel, Company = company.PublicId });
        await SaveMembershipAsync(ct).ConfigureAwait(false);

        // Notifying the company's admins arrives with the notifications module.
        accessNotifier.Changed(user.PublicId);
        var view = new MembershipView(company.PublicId, company.DisplayName, membership.MemberRole, membership.Status,
            membership.CanBeAssigned);
        return new AcceptedInvitation(view, idCheck?.PublicId, RoleId.CompanyMember);
    }

    /// <summary>A person is one provider at a time: not an individual worker and not in another company.</summary>
    private async Task EnsureNoOtherProviderIdentityAsync(long userId, CancellationToken ct)
    {
        var isMember = await db.Set<CompanyMember>()
            .AnyAsync(m => m.UserId == userId && m.Status == MemberStatus.Active, ct).ConfigureAwait(false);
        var isIndividualWorker = await db.Set<Provider>()
            .AnyAsync(p => p.OwnerUserId == userId
                           && p.Type == ProviderType.Individual
                           && p.Status != ProviderStatus.Rejected, ct)
            .ConfigureAwait(false);
        if (isMember || isIndividualWorker)
        {
            throw ProviderErrors.Conflict(ProviderErrors.IdentityConflict,
                "You are already registered as a worker or company member.");
        }
    }

    /// <summary>A new draft ID check for the member (linked to their earlier one, if any).</summary>
    private async Task<ProviderApplication> OpenIdCheckAsync(long userId, long companyId, CancellationToken ct)
    {
        var previousId = await db.Set<ProviderApplication>().AsNoTracking()
            .Where(a => a.ApplicantUserId == userId && a.Type == ApplicationType.Member)
            .OrderByDescending(a => a.Id)
            .Select(a => (long?)a.Id)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        var application = new ProviderApplication
        {
            Type = ApplicationType.Member,
            ApplicantUserId = userId,
            CompanyProviderId = companyId,
            PreviousApplicationId = previousId,
        };
        db.Set<ProviderApplication>().Add(application);
        return application;
    }

    private async Task SaveMembershipAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // The same person accepted twice at the same moment: the "one active company" rule stopped the second.
            throw CompanyErrors.NotPending();
        }
    }

    private async Task<CompanyInvitation> FindByTokenAsync(string token, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 100)
        {
            throw AppException.NotFound();
        }

        var hash = Secrets.HashToken(token);
        return await db.Set<CompanyInvitation>().FirstOrDefaultAsync(i => i.TokenHash == hash, ct)
                   .ConfigureAwait(false)
               ?? throw AppException.NotFound();
    }

    private async Task<User> EnsureInvitedNumberAsync(CompanyInvitation invitation, long userId, CancellationToken ct)
    {
        var user = await db.Set<User>().FirstAsync(u => u.Id == userId, ct).ConfigureAwait(false);
        return user.PhoneNumber == invitation.PhoneNumber ? user : throw CompanyErrors.PhoneMismatch();
    }

    private async Task StoreExpiryIfDueAsync(CompanyInvitation invitation, CancellationToken ct)
    {
        if (InvitationViews.MarkExpiredIfDue(invitation, clock.UtcNow.UtcDateTime))
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
    }
}
