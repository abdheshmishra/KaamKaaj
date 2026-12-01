using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Companies.Contracts;

/// <summary>
/// The new membership. <c>ApplicationId</c> is the ID check the new member fills in next (null when their ID is
/// already verified).
/// </summary>
public sealed record AcceptedInvitation(MembershipView Membership, Guid? ApplicationId, RoleId RoleGranted);

public sealed record MembershipView(
    Guid CompanyId,
    string CompanyTradeName,
    MemberRole MemberRole,
    MemberStatus Status,
    bool CanBeAssigned);
