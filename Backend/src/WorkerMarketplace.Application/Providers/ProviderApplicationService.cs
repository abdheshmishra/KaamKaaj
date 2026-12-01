using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// The applicant's side of provider sign-up: start an application and read it.
/// A person has one identity: either an individual worker or a company member, never both.
/// </summary>
public sealed class ProviderApplicationService(
    IAppDbContext db,
    IClock clock,
    ICurrentUser currentUser,
    IUserAccessNotifier accessNotifier,
    ApplicationLookup lookup,
    ApplicationViewBuilder views)
{
    private static readonly ApplicationStatus[] OpenStatuses =
    [
        ApplicationStatus.Draft, ApplicationStatus.Submitted, ApplicationStatus.UnderReview,
        ApplicationStatus.ChangesRequested,
    ];

    /// <summary>Starts an application of the given kind; only one of each kind may be open at a time.</summary>
    public async Task<ApplicationView> StartAsync(ApplicationType type, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var now = clock.UtcNow.UtcDateTime;
        var user = await db.Set<User>().FirstAsync(u => u.Id == userId, ct).ConfigureAwait(false);
        await EnsureNoOpenApplicationAsync(userId, type, ct).ConfigureAwait(false);
        var standing = await LoadStandingAsync(userId, type, ct).ConfigureAwait(false);

        var application = new ProviderApplication
        {
            Type = type,
            ApplicantUserId = userId,
            PreviousApplicationId = standing.PreviousApplicationId,
        };
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            await PrepareAsync(application, user, standing, now, token).ConfigureAwait(false);

            db.Set<ProviderApplication>().Add(application);
            await db.SaveChangesAsync(token).ConfigureAwait(false);
            if (transaction is not null)
            {
                await transaction.CommitAsync(token).ConfigureAwait(false);
            }

            accessNotifier.Changed(user.PublicId);
            return await views.BuildAsync(application, token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }

    /// <summary>The caller's latest application of each kind.</summary>
    public async Task<MyApplications> MineAsync(CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var rows = await (from application in db.Set<ProviderApplication>().AsNoTracking()
                          join provider in db.Set<Provider>().AsNoTracking()
                              on application.ProviderId equals provider.Id into providers
                          from provider in providers.DefaultIfEmpty()
                          where application.ApplicantUserId == userId
                          orderby application.Id descending
                          select new { Application = application, Provider = provider })
            .ToListAsync(ct).ConfigureAwait(false);

        var latest = rows
            .GroupBy(row => row.Application.Type)
            .Select(group => group.First())
            .Select(row => new ApplicationSummary(row.Application.PublicId, row.Application.Type, row.Application.Status,
                row.Application.CurrentStep, row.Application.SubmittedAt,
                row.Application.Status == ApplicationStatus.Rejected ? row.Provider?.ReapplyAllowedAfter : null))
            .ToList();

        // Invitations to join a company are added together with the company team feature.
        return new MyApplications(latest, PendingInvitation: null);
    }

    public async Task<ApplicationView> GetAsync(Guid applicationId, CancellationToken ct)
    {
        var application = await lookup.FindOwnAsync(applicationId, ct).ConfigureAwait(false);
        return await views.BuildAsync(application, ct).ConfigureAwait(false);
    }

    private async Task EnsureNoOpenApplicationAsync(long userId, ApplicationType type, CancellationToken ct)
    {
        var openId = await db.Set<ProviderApplication>().AsNoTracking()
            .Where(a => a.ApplicantUserId == userId && a.Type == type && OpenStatuses.Contains(a.Status))
            .Select(a => (Guid?)a.PublicId)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (openId is { } id)
        {
            throw new AppException(ErrorKind.Conflict, ProviderErrors.ApplicationAlreadyOpen,
                    "You already have an application in progress.")
                .WithDetail("applicationId", id);
        }
    }

    private async Task<ApplicantStanding> LoadStandingAsync(long userId, ApplicationType type, CancellationToken ct)
    {
        var membership = await db.Set<CompanyMember>()
            .FirstOrDefaultAsync(m => m.UserId == userId && m.Status == MemberStatus.Active, ct).ConfigureAwait(false);
        var individual = await db.Set<Provider>()
            .FirstOrDefaultAsync(p => p.OwnerUserId == userId && p.Type == ProviderType.Individual, ct)
            .ConfigureAwait(false);
        var worker = await db.Set<WorkerProfile>().AsNoTracking()
            .FirstOrDefaultAsync(w => w.UserId == userId, ct).ConfigureAwait(false);
        var previousApplicationId = await db.Set<ProviderApplication>().AsNoTracking()
            .Where(a => a.ApplicantUserId == userId && a.Type == type)
            .OrderByDescending(a => a.Id)
            .Select(a => (long?)a.Id)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        return new ApplicantStanding
        {
            Membership = membership,
            Individual = individual,
            Worker = worker,
            PreviousApplicationId = previousApplicationId,
        };
    }

    /// <summary>Checks the person may start this kind of application and links it to its provider or company.</summary>
    private async Task PrepareAsync(ProviderApplication application, User user, ApplicantStanding standing, DateTime now,
        CancellationToken ct)
    {
        switch (application.Type)
        {
            case ApplicationType.Individual:
                await PrepareIndividualAsync(application, user, standing, now, ct).ConfigureAwait(false);
                break;
            case ApplicationType.Company:
                await PrepareCompanyAsync(application, user, standing, now, ct).ConfigureAwait(false);
                break;
            case ApplicationType.Member:
                PrepareMemberCheck(application, standing);
                break;
            case ApplicationType.IdChange:
                PrepareIdChange(application, standing);
                break;
        }
    }

    private async Task PrepareIndividualAsync(ProviderApplication application, User user, ApplicantStanding standing,
        DateTime now, CancellationToken ct)
    {
        // Not also a company member, and not already an active individual worker.
        if (standing.Membership is not null
            || standing.Individual is { Status: ProviderStatus.Approved or ProviderStatus.Suspended })
        {
            throw ProviderErrors.Conflict(ProviderErrors.IdentityConflict,
                "You are already registered as a worker or company member.");
        }

        EnsureReapplyAllowed(standing.Individual, now);
        if (standing.Individual is null)
        {
            standing.Individual = new Provider { Type = ProviderType.Individual, OwnerUserId = user.Id };
            db.Set<Provider>().Add(standing.Individual);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }

        standing.Individual.Status = ProviderStatus.Draft;
        application.ProviderId = standing.Individual.Id;
        await GrantRoleAsync(user, RoleId.IndividualWorker, now, ct).ConfigureAwait(false);
    }

    private async Task PrepareCompanyAsync(ProviderApplication application, User user, ApplicantStanding standing,
        DateTime now, CancellationToken ct)
    {
        if (standing.Individual is not null && standing.Individual.Status != ProviderStatus.Rejected)
        {
            throw ProviderErrors.Conflict(ProviderErrors.IdentityConflict,
                "You are already registered as an individual worker.");
        }

        var company = standing.Membership is null
            ? await CreateCompanyAsync(user.Id, now, ct).ConfigureAwait(false)
            : await ReopenOwnCompanyAsync(standing.Membership, user.Id, now, ct).ConfigureAwait(false);
        application.ProviderId = company.Id;
        await GrantRoleAsync(user, RoleId.CompanyAdmin, now, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// A new company, with the applicant as its admin (not assignable to jobs until their ID is verified).
    /// </summary>
    private async Task<Provider> CreateCompanyAsync(long userId, DateTime now, CancellationToken ct)
    {
        var company = new Provider { Type = ProviderType.Company, OwnerUserId = userId };
        db.Set<Provider>().Add(company);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        db.Set<CompanyMember>().Add(new CompanyMember
        {
            CompanyProviderId = company.Id,
            UserId = userId,
            MemberRole = MemberRole.CompanyAdmin,
            Status = MemberStatus.Active,
            JoinedAt = now,
            CanBeAssigned = false,
        });
        return company;
    }

    /// <summary>A new round for the company the applicant owns and administers.</summary>
    private async Task<Provider> ReopenOwnCompanyAsync(CompanyMember membership, long userId, DateTime now,
        CancellationToken ct)
    {
        var company = await db.Set<Provider>()
            .FirstAsync(p => p.Id == membership.CompanyProviderId, ct).ConfigureAwait(false);
        if (membership.MemberRole != MemberRole.CompanyAdmin || company.OwnerUserId != userId)
        {
            throw ProviderErrors.Conflict(ProviderErrors.IdentityConflict, "You are a member of another company.");
        }

        EnsureReapplyAllowed(company, now);
        if (company.Status != ProviderStatus.Approved)
        {
            // An approved company stays bookable while its new round is reviewed.
            company.Status = ProviderStatus.Draft;
        }

        return company;
    }

    private static void PrepareMemberCheck(ProviderApplication application, ApplicantStanding standing)
    {
        if (standing.Membership is null || standing.Worker?.IdVerifiedAt is not null)
        {
            throw ProviderErrors.Conflict(ProviderErrors.IdentityConflict,
                "This check is for company members whose ID isn't verified yet.");
        }

        application.CompanyProviderId = standing.Membership.CompanyProviderId;
    }

    private static void PrepareIdChange(ProviderApplication application, ApplicantStanding standing)
    {
        if (standing.Worker?.IdVerifiedAt is null)
        {
            throw ProviderErrors.Conflict(ProviderErrors.IdentityConflict,
                "Only people with a verified ID can request an ID change.");
        }

        application.ProviderId = standing.Individual?.Id;
        application.CompanyProviderId = standing.Membership?.CompanyProviderId;
    }

    /// <summary>A rejected applicant waits for the waiting period before applying again.</summary>
    private static void EnsureReapplyAllowed(Provider? provider, DateTime now)
    {
        if (provider is { Status: ProviderStatus.Rejected, ReapplyAllowedAfter: { } allowedFrom } && allowedFrom > now)
        {
            throw new AppException(ErrorKind.Conflict, ProviderErrors.ReapplyNotYetAllowed,
                    "You can apply again after the waiting period.")
                .WithDetail("reapplyAllowedFromUtc", allowedFrom);
        }
    }

    /// <summary>Gives the user the role, or gives it back if it was revoked.</summary>
    private async Task GrantRoleAsync(User user, RoleId role, DateTime now, CancellationToken ct)
    {
        var existing = await db.Set<UserRole>()
            .FirstOrDefaultAsync(r => r.UserId == user.Id && r.RoleId == role, ct).ConfigureAwait(false);
        if (existing is null)
        {
            db.Set<UserRole>().Add(new UserRole { UserId = user.Id, RoleId = role, GrantedAt = now });
        }
        else if (existing.RevokedAt is not null)
        {
            existing.RevokedAt = null;
            existing.GrantedAt = now;
        }
    }

    /// <summary>What the applicant already is: company member, individual provider, verified worker.</summary>
    private sealed class ApplicantStanding
    {
        public CompanyMember? Membership { get; init; }

        /// <summary>Set when a first individual application creates the provider row.</summary>
        public Provider? Individual { get; set; }

        public WorkerProfile? Worker { get; init; }

        public long? PreviousApplicationId { get; init; }
    }
}
