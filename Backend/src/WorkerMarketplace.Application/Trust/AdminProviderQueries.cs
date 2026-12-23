using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Payments;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Trust.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Trust;

/// <summary>
/// Providers and companies as admins see them (§7): search and detail. Money is shown only with
/// <c>payments.view</c>; KYC documents are never shown here (they stay on the KYC pages).
/// </summary>
public sealed class AdminProviderQueries(
    IAppDbContext db,
    ICurrentUser currentUser,
    AuditTrail audit,
    PayoutMath payouts)
{
    public async Task<AdminProviderList> SearchAsync(ProviderSearchRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var providers = db.Set<Provider>().AsNoTracking().Where(p => p.Status != ProviderStatus.Draft);
        var filters = request.Filters;
        if (!string.IsNullOrWhiteSpace(request.Q))
        {
            providers = Matching(providers, request.Q.Trim());
        }

        if (filters?.Type is { Count: > 0 } typeNames)
        {
            var types = typeNames.Select(Enum.Parse<ProviderType>).ToList();
            providers = providers.Where(p => types.Contains(p.Type));
        }

        if (filters?.Status is { Count: > 0 } statusNames)
        {
            var statuses = statusNames.Select(Enum.Parse<ProviderStatus>).ToList();
            providers = providers.Where(p => statuses.Contains(p.Status));
        }

        if (filters?.CategoryId is { } categoryId)
        {
            providers = providers.Where(p => (from ps in db.Set<ProviderService>()
                                              join s in db.Set<Service>() on ps.ServiceId equals s.Id
                                              where ps.ProviderId == p.Id && ps.IsActive && s.CategoryId == categoryId
                                              select ps.ProviderId).Any());
        }

        if (filters?.WardId is { } wardId)
        {
            providers = providers.Where(p => db.Set<ProviderServiceArea>()
                .Any(a => a.ProviderId == p.Id && a.IsActive && a.WardId == wardId));
        }

        var page = request.Page ?? 1;
        var size = request.PageSize ?? 20;
        var total = await providers.CountAsync(ct).ConfigureAwait(false);
        var rows = await providers.OrderBy(p => p.DisplayName).ThenBy(p => p.Id).Skip((page - 1) * size).Take(size)
            .Select(p => new
            {
                p.Id, p.PublicId, p.Type, p.DisplayName, p.Status, p.RatingAverage, p.RatingCount, p.CompletedJobCount,
                Members = db.Set<CompanyMember>().Count(m => m.CompanyProviderId == p.Id && m.Status == MemberStatus.Active),
            })
            .ToListAsync(ct).ConfigureAwait(false);
        var ids = rows.Select(r => r.Id).ToList();
        var badges = (await db.Set<ProviderBadge>().AsNoTracking()
                .Where(b => ids.Contains(b.ProviderId) && b.RevokedAt == null)
                .Select(b => new { b.ProviderId, b.Badge }).ToListAsync(ct).ConfigureAwait(false))
            .GroupBy(b => b.ProviderId)
            .ToDictionary(g => g.Key, g => g.Select(b => b.Badge.ToString()).Distinct().ToList());
        var items = rows.Select(r => new AdminProviderItem(r.PublicId, r.Type.ToString(), r.DisplayName,
            r.Status.ToString(), r.RatingAverage, r.RatingCount, r.CompletedJobCount,
            badges.GetValueOrDefault(r.Id, []), r.Members)).ToList();
        return new AdminProviderList(items, page, size, total);
    }

    public async Task<AdminProviderDetail> DetailAsync(Guid id, StaffView view, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(view);
        var provider = await db.Set<Provider>().AsNoTracking().FirstOrDefaultAsync(p => p.PublicId == id, ct)
                           .ConfigureAwait(false)
                       ?? throw AppException.NotFound();
        var owner = await db.Set<User>().AsNoTracking().Where(u => u.Id == provider.OwnerUserId)
            .Select(u => new ProviderOwner(u.PublicId, u.FullName, u.Status.ToString())).FirstAsync(ct)
            .ConfigureAwait(false);
        var company = provider.Type == ProviderType.Company
            ? await CompanyAsync(provider.Id, ct).ConfigureAwait(false)
            : null;
        var badges = await db.Set<ProviderBadge>().AsNoTracking()
            .Where(b => b.ProviderId == provider.Id && b.RevokedAt == null).OrderBy(b => b.GrantedAt)
            .Select(b => new { b.PublicId, b.Badge, b.CategoryId, b.GrantedAt }).ToListAsync(ct).ConfigureAwait(false);
        var services = await (from ps in db.Set<ProviderService>().AsNoTracking()
                              join s in db.Set<Service>().AsNoTracking() on ps.ServiceId equals s.Id
                              where ps.ProviderId == provider.Id
                              orderby s.NameEn
                              select new { ps.ServiceId, s.NameEn, ps.Rate, ps.RateStatus, ps.IsActive })
            .ToListAsync(ct).ConfigureAwait(false);
        var activeBookings = await db.Set<Booking>().AsNoTracking()
            .CountAsync(b => b.ProviderId == provider.Id && BookingStatuses.Active.Contains(b.Status), ct)
            .ConfigureAwait(false);

        ProviderEarnings? earnings = null;
        ProviderPayoutAccount? payoutAccount = null;
        if (view.Payments)
        {
            var position = await payouts.PositionAsync(provider.Id, null, ct).ConfigureAwait(false);
            earnings = new ProviderEarnings(position.Payable, position.HeldForDispute, position.CashCommissionOwed,
                position.RecoveryPending);
            var accounts = await db.Set<PayoutAccount>().AsNoTracking()
                .Where(a => a.ProviderId == provider.Id
                            && (a.Status == PayoutAccountStatus.Active || a.Status == PayoutAccountStatus.PendingReview))
                .ToListAsync(ct).ConfigureAwait(false);
            var active = accounts.FirstOrDefault(a => a.Status == PayoutAccountStatus.Active);
            var pending = accounts.FirstOrDefault(a => a.Status == PayoutAccountStatus.PendingReview);
            var shown = active ?? pending;
            payoutAccount = shown is null
                ? null
                : new ProviderPayoutAccount(shown.PublicId, "•••• " + shown.AccountNumberLast4, shown.Status.ToString(),
                    shown.HolderNameMismatch, active is not null ? pending?.PublicId : null);
        }

        var actions = new List<string>();
        if (view.Restrict)
        {
            if (provider.Status == ProviderStatus.Approved)
            {
                actions.Add("suspendProvider");
            }
            else if (provider.Status == ProviderStatus.Suspended)
            {
                actions.Add("reactivateProvider");
            }
        }

        await audit.RecordNowAsync("provider.view", nameof(Provider), provider.PublicId.ToString(),
            currentUser.RequireUserId(), currentUser.StaffRole(), new { money = view.Payments }, ct).ConfigureAwait(false);
        return new AdminProviderDetail(provider.PublicId, provider.Type.ToString(), provider.DisplayName,
            provider.Status.ToString(), provider.ApprovedAt, provider.RatingAverage, provider.RatingCount,
            provider.CompletedJobCount, owner, company,
            badges.Select(b => new BadgeView(b.PublicId, b.Badge.ToString(), b.CategoryId, b.GrantedAt)).ToList(),
            services.Select(s => new ProviderServiceView(s.ServiceId, s.NameEn, s.Rate, s.RateStatus.ToString(), s.IsActive))
                .ToList(),
            earnings, payoutAccount, activeBookings, actions)
        {
            Etag = Concurrency.ETag(provider.RowVersion),
        };
    }

    private async Task<CompanyBlock?> CompanyAsync(long providerId, CancellationToken ct)
    {
        var profile = await db.Set<CompanyProfile>().AsNoTracking().FirstOrDefaultAsync(c => c.ProviderId == providerId, ct)
            .ConfigureAwait(false);
        if (profile is null)
        {
            return null;
        }

        var members = await (from m in db.Set<CompanyMember>().AsNoTracking()
                             join u in db.Set<User>().AsNoTracking() on m.UserId equals u.Id
                             join w in db.Set<WorkerProfile>().AsNoTracking() on m.UserId equals w.UserId into ws
                             from w in ws.DefaultIfEmpty()
                             where m.CompanyProviderId == providerId
                             orderby m.MemberRole, u.FullName
                             select new
                             {
                                 u.PublicId, u.FullName, m.MemberRole, m.Status, m.IsOnDuty,
                                 Verified = w != null && w.IdVerifiedAt != null,
                                 Kyc = db.Set<ProviderApplication>()
                                     .Where(a => a.ApplicantUserId == m.UserId && a.Status != ApplicationStatus.Draft)
                                     .OrderByDescending(a => a.Id).Select(a => (ApplicationStatus?)a.Status).FirstOrDefault(),
                             })
            .ToListAsync(ct).ConfigureAwait(false);
        return new CompanyBlock(profile.LegalName, profile.TradeName, profile.RegistrationNo, profile.PanVatNo,
            PhoneMask.Mask(profile.ContactPhone),
            members.Select(m => new CompanyMemberView(m.PublicId, m.FullName, m.MemberRole.ToString(), m.Status.ToString(),
                m.Kyc?.ToString() ?? (m.Verified ? "Approved" : null), m.IsOnDuty)).ToList());
    }

    /// <summary>Display, legal or trade name, registration or PAN/VAT number, the owner's phone, or a public id.</summary>
    private IQueryable<Provider> Matching(IQueryable<Provider> providers, string text)
    {
        if (Guid.TryParse(text, out var publicId))
        {
            return providers.Where(p => p.PublicId == publicId);
        }

        var phone = PhoneNumber.TryNormalise(text, out var e164) ? e164 : null;
        return providers.Where(p =>
            p.DisplayName.Contains(text)
            || db.Set<CompanyProfile>().Any(c => c.ProviderId == p.Id
                                                 && (c.LegalName.Contains(text) || c.TradeName.Contains(text)
                                                     || c.RegistrationNo == text || c.PanVatNo == text
                                                     || (phone != null && c.ContactPhone == phone)))
            || (phone != null && db.Set<User>().Any(u => u.Id == p.OwnerUserId && u.PhoneNumber == phone)));
    }
}
