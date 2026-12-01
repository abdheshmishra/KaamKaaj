using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// Whether customers can book a provider right now, and the reasons when they can't. Shown to the provider on their
/// own profile and used for the public profile.
/// </summary>
public sealed class ProviderBookability(IAppDbContext db)
{
    /// <summary>Why customers can or cannot book this provider right now.</summary>
    public async Task<Bookability> CheckAsync(Provider provider, CancellationToken ct)
    {
        var reasons = new List<string>();
        if (provider.Type == ProviderType.Individual)
        {
            if (!provider.IsOnDuty)
            {
                reasons.Add("OffDuty");
            }

            if (await HasPendingIdChangeAsync(provider.OwnerUserId, ct).ConfigureAwait(false))
            {
                reasons.Add("IdChangePending");
            }
        }
        else if (!await HasAssignableMemberAsync(provider.Id, ct).ConfigureAwait(false))
        {
            // A company takes jobs through its members: at least one must be on duty with a checked ID.
            reasons.Add("NoAssignableMembers");
        }

        var offered = await OfferedServicesAsync(provider.Id, ct).ConfigureAwait(false);
        if (!offered.Any(s => s.IsOpen && (s.BookingMode == BookingMode.Quotation || s.HasActiveRate)))
        {
            reasons.Add("NoActiveRates");
        }

        if (!await HasEnabledAreaAsync(provider.Id, ct).ConfigureAwait(false))
        {
            reasons.Add("NoAreas");
        }

        var hasHours = await db.Set<AvailabilityRule>()
            .AnyAsync(r => r.ProviderId == provider.Id && r.IsActive, ct).ConfigureAwait(false);
        if (!hasHours)
        {
            reasons.Add("NoHours");
        }

        if (await IsAccountLimitedAsync(provider.OwnerUserId, ct).ConfigureAwait(false))
        {
            reasons.Add("AccountRestricted");
        }

        var isBookable = reasons.Count == 0 && provider.Status == ProviderStatus.Approved;
        return new Bookability(isBookable, reasons, offered.Count(s => s.RateStatus == RateStatus.OutOfRange));
    }

    private Task<bool> HasAssignableMemberAsync(long companyId, CancellationToken ct) =>
        (from member in db.Set<CompanyMember>()
         join user in db.Set<User>() on member.UserId equals user.Id
         join worker in db.Set<WorkerProfile>() on member.UserId equals worker.UserId
         where member.CompanyProviderId == companyId
               && member.Status == MemberStatus.Active
               && member.CanBeAssigned
               && member.IsOnDuty
               && user.Status == UserStatus.Active
               && worker.IdVerifiedAt != null
               && !worker.IdChangePendingReview
         select member.Id)
        .AnyAsync(ct);

    private Task<bool> HasPendingIdChangeAsync(long ownerUserId, CancellationToken ct) =>
        db.Set<WorkerProfile>().AnyAsync(w => w.UserId == ownerUserId && w.IdChangePendingReview, ct);

    private async Task<List<OfferedRate>> OfferedServicesAsync(long providerId, CancellationToken ct)
    {
        var rows = await (from offered in db.Set<ProviderService>().AsNoTracking()
                          join service in db.Set<Service>().AsNoTracking() on offered.ServiceId equals service.Id
                          join category in db.Set<ServiceCategory>().AsNoTracking() on service.CategoryId equals category.Id
                          where offered.ProviderId == providerId && offered.IsActive
                          select new
                          {
                              offered.Rate,
                              offered.RateStatus,
                              service.BookingMode,
                              IsOpen = service.IsActive && category.IsActive,
                          })
            .ToListAsync(ct).ConfigureAwait(false);
        return rows.Select(row => new OfferedRate(row.Rate, row.RateStatus, row.BookingMode, row.IsOpen)).ToList();
    }

    private Task<bool> HasEnabledAreaAsync(long providerId, CancellationToken ct) =>
        (from area in db.Set<ProviderServiceArea>()
         join ward in db.Set<Ward>() on area.WardId equals ward.Id
         where area.ProviderId == providerId && area.IsActive && ward.IsEnabled
         select area)
        .AnyAsync(ct);

    private Task<bool> IsAccountLimitedAsync(long ownerUserId, CancellationToken ct) =>
        db.Set<User>().AnyAsync(u => u.Id == ownerUserId
                                     && (u.Status == UserStatus.Restricted || u.Status == UserStatus.Suspended), ct);

    /// <summary>One offered service, as far as bookability needs it.</summary>
    private sealed record OfferedRate(decimal? Rate, RateStatus RateStatus, BookingMode BookingMode, bool IsOpen)
    {
        public bool HasActiveRate => Rate != null && RateStatus == RateStatus.Active;
    }
}
