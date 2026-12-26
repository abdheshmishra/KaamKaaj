using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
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
/// The company admin's side of invitations: invite a person by phone (an SMS with a one-time link), and cancel an
/// invitation that hasn't been used.
/// </summary>
public sealed class CompanyInvitationService(
    IAppDbContext db,
    IClock clock,
    ICurrentUser currentUser,
    ISmsSender sms,
    IPublicBaseUrl publicBaseUrl,
    IOptions<CompanyOptions> options,
    AuditTrail audit,
    CurrentCompanyLookup companies)
{
    public async Task<InvitationItem> InviteAsync(InviteRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        PhoneNumber.TryNormalise(request.PhoneNumber, out var phone);
        var me = await db.Set<User>().AsNoTracking().FirstAsync(u => u.Id == currentUser.RequireUserId(), ct)
            .ConfigureAwait(false);
        if (phone == me.PhoneNumber)
        {
            throw ProviderErrors.Field("phoneNumber", CompanyErrors.OwnPhone, "You can't invite your own number.");
        }

        var company = await companies.FindMyCompanyAsync(ct).ConfigureAwait(false);
        await EnsureInviteeEligibleAsync(phone, ct).ConfigureAwait(false);

        var now = clock.UtcNow.UtcDateTime;
        var token = Secrets.NewInvitationToken();
        var invitation = new CompanyInvitation
        {
            CompanyProviderId = company.Id,
            PhoneNumber = phone,
            DisplayName = InputText.TrimOrNull(request.DisplayName),
            TokenHash = Secrets.HashToken(token),
            ExpiresAt = now.AddDays(options.Value.InvitationExpiryDays),
        };
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            await CloseOpenInvitationAsync(company.Id, phone, request.Resend == true, now, attemptToken)
                .ConfigureAwait(false);
            db.Set<CompanyInvitation>().Add(invitation);
            audit.Add("company.invite", "CompanyInvitation", invitation.PublicId.ToString(), me.Id,
                currentUser.Role ?? nameof(RoleId.CompanyAdmin),
                after: new { MaskedPhone = InvitationViews.MaskedPhone(phone), invitation.ExpiresAt });
            await SaveNewInvitationAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        // Without an SMS company they still find the invitation in the app after signing in with this number.
        if (sms.IsConfigured)
        {
            await sms.SendAsync(phone, InvitationMessage(company.DisplayName, token), ct).ConfigureAwait(false);
        }

        return InvitationViews.ItemOf(invitation, now);
    }

    /// <summary>Cancels a pending invitation; its link stops working.</summary>
    public async Task RevokeAsync(Guid invitationId, CancellationToken ct)
    {
        var company = await companies.FindMyCompanyAsync(ct).ConfigureAwait(false);
        var invitation = await db.Set<CompanyInvitation>()
            .FirstOrDefaultAsync(i => i.PublicId == invitationId, ct).ConfigureAwait(false);
        if (invitation is null)
        {
            throw AppException.NotFound();
        }

        if (invitation.CompanyProviderId != company.Id)
        {
            throw await companies.DenyOtherCompanyAsync("CompanyInvitation", invitationId, ct).ConfigureAwait(false);
        }

        var now = clock.UtcNow.UtcDateTime;
        if (InvitationViews.MarkExpiredIfDue(invitation, now))
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }

        if (invitation.Status != InvitationStatus.Pending)
        {
            throw CompanyErrors.NotPending();
        }

        invitation.Status = InvitationStatus.Revoked;
        audit.Add("company.invite-revoke", "CompanyInvitation", invitation.PublicId.ToString(),
            currentUser.RequireUserId(), currentUser.Role ?? nameof(RoleId.CompanyAdmin));
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Clears the way for a new invitation to this phone: an expired one is marked expired; a pending one is
    /// cancelled when the admin asked to resend, and otherwise blocks the new invitation.
    /// </summary>
    private async Task CloseOpenInvitationAsync(long companyId, string phone, bool resend, DateTime now,
        CancellationToken ct)
    {
        var pending = await db.Set<CompanyInvitation>()
            .FirstOrDefaultAsync(i => i.CompanyProviderId == companyId
                                      && i.PhoneNumber == phone
                                      && i.Status == InvitationStatus.Pending, ct)
            .ConfigureAwait(false);
        if (pending is null)
        {
            return;
        }

        if (!InvitationViews.MarkExpiredIfDue(pending, now))
        {
            if (!resend)
            {
                throw new AppException(ErrorKind.Conflict, CompanyErrors.InvitationAlreadyPending,
                    "This number already has a pending invitation.");
            }

            pending.Status = InvitationStatus.Revoked;
        }

        // Save now (inside the caller's transaction), so the "one pending invitation per phone" rule sees the old
        // one closed before the new one is added.
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// A person can belong to one company at a time and can't be both an individual worker and a company member.
    /// The answer is the same in every case, so it never reveals which company someone works for.
    /// </summary>
    private async Task EnsureInviteeEligibleAsync(string phone, CancellationToken ct)
    {
        var userId = await db.Set<User>().Where(u => u.PhoneNumber == phone).Select(u => (long?)u.Id)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (userId is null)
        {
            return;
        }

        var isMember = await db.Set<CompanyMember>()
            .AnyAsync(m => m.UserId == userId && m.Status == MemberStatus.Active, ct).ConfigureAwait(false);
        var isIndividualWorker = await db.Set<Provider>()
            .AnyAsync(p => p.OwnerUserId == userId
                           && p.Type == ProviderType.Individual
                           && p.Status != ProviderStatus.Rejected, ct)
            .ConfigureAwait(false);
        if (isMember || isIndividualWorker)
        {
            throw new AppException(ErrorKind.Conflict, CompanyErrors.InviteeNotEligible,
                "This number can't be invited.");
        }
    }

    private async Task SaveNewInvitationAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // Another admin invited the same number at the same moment (unique index on pending invitations).
            throw new AppException(ErrorKind.Conflict, CompanyErrors.InvitationAlreadyPending,
                "This number already has a pending invitation.");
        }
    }

    private string InvitationMessage(string companyName, string token)
    {
        var configured = options.Value.InvitationLinkBaseUrl;
        var baseUrl = (string.IsNullOrWhiteSpace(configured) ? publicBaseUrl.BaseUrl : configured).TrimEnd('/');
        var days = options.Value.InvitationExpiryDays;
        return $"{companyName} invited you to join their team on Worker Marketplace. "
               + $"Open {baseUrl}/invite/{token} within {days} days.";
    }
}
