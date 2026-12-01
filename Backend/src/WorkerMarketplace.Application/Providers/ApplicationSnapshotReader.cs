using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// Reads what an application currently holds: draft values where the round has them, otherwise the live rows.
/// Then asks <see cref="ApplicationStepChecker"/> what each step still needs.
/// </summary>
public sealed class ApplicationSnapshotReader(IAppDbContext db, ApplicationLookup lookup, ApplicationStepChecker checker)
{
    internal async Task<ApplicationSnapshot> ReadAsync(ProviderApplication application, CancellationToken ct)
    {
        var provider = application.ProviderId is { } providerId
            ? await db.Set<Provider>().AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == providerId, ct).ConfigureAwait(false)
            : null;
        var draft = ApplicationDraft.ReadFrom(application);
        var worker = await db.Set<WorkerProfile>().AsNoTracking()
            .FirstOrDefaultAsync(w => w.UserId == application.ApplicantUserId, ct).ConfigureAwait(false);
        var documents = await db.Set<KycDocument>().AsNoTracking()
            .Where(d => d.ApplicationId == application.Id && d.IsActive)
            .OrderBy(d => d.Id)
            .ToListAsync(ct).ConfigureAwait(false);

        List<Service> services = [];
        Dictionary<int, (decimal? Rate, RateStatus Status)> rates = [];
        List<int> wardIds = [];
        List<DayView> weekly = [];
        var company = draft.Company;
        if (provider is not null)
        {
            var liveServices = await db.Set<ProviderService>().AsNoTracking()
                .Where(s => s.ProviderId == provider.Id)
                .ToListAsync(ct).ConfigureAwait(false);
            services = await ReadServicesAsync(draft, liveServices, ct).ConfigureAwait(false);
            rates = MergeRates(liveServices, services, draft);
            wardIds = draft.WardIds ?? await ReadLiveWardIdsAsync(provider.Id, ct).ConfigureAwait(false);
            weekly = draft.Weekly ?? await ReadLiveWeeklyAsync(provider.Id, ct).ConfigureAwait(false);
            company ??= await ReadLiveCompanyAsync(provider, ct).ConfigureAwait(false);
        }

        var snapshot = new ApplicationSnapshot
        {
            Provider = provider,
            IsReReview = await lookup.IsReReviewAsync(application, ct).ConfigureAwait(false),
            Personal = draft.Personal ?? LivePersonal(application, provider, worker),
            Documents = documents,
            Services = services,
            ExperienceYears = draft.ExperienceYears ?? worker?.ExperienceYears,
            Rates = rates,
            WardIds = wardIds,
            Weekly = weekly,
            Company = company,
        };
        await checker.AddProblemsAsync(application.Type, snapshot, ct).ConfigureAwait(false);
        return snapshot;
    }

    private static DraftPersonal? LivePersonal(ProviderApplication application, Provider? provider, WorkerProfile? worker)
    {
        if (worker is null)
        {
            return null;
        }

        // The profile photo belongs to the individual provider; other kinds of application have none.
        var photoFileId = application.Type == ApplicationType.Individual ? provider?.ProfilePhotoFileId : null;
        return new DraftPersonal(worker.LegalFullName, worker.DateOfBirth, worker.Gender, photoFileId, worker.AddressText,
            worker.HomeWardId, worker.EmergencyContactName, worker.EmergencyContactPhone,
            worker.EmergencyContactRelation);
    }

    /// <summary>The draft's chosen services, or else the provider's active services.</summary>
    private async Task<List<Service>> ReadServicesAsync(ApplicationDraft draft, List<ProviderService> liveServices,
        CancellationToken ct)
    {
        if (draft.ServiceIds is { } draftIds)
        {
            return await db.Set<Service>().AsNoTracking()
                .Where(s => draftIds.Contains(s.PublicId))
                .ToListAsync(ct).ConfigureAwait(false);
        }

        var activeIds = liveServices.Where(s => s.IsActive).Select(s => s.ServiceId).ToList();
        return await db.Set<Service>().AsNoTracking()
            .Where(s => activeIds.Contains(s.Id))
            .ToListAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Live rates, with the draft's rates on top for services that are still chosen.</summary>
    private static Dictionary<int, (decimal? Rate, RateStatus Status)> MergeRates(List<ProviderService> liveServices,
        List<Service> services, ApplicationDraft draft)
    {
        var rates = liveServices.ToDictionary(s => s.ServiceId, s => (s.Rate, s.RateStatus));
        foreach (var (servicePublicId, rate) in draft.Rates ?? [])
        {
            if (services.FirstOrDefault(s => s.PublicId == servicePublicId) is { } service)
            {
                rates[service.Id] = (rate, RateStatus.Active);
            }
        }

        return rates;
    }

    private Task<List<int>> ReadLiveWardIdsAsync(long providerId, CancellationToken ct) =>
        db.Set<ProviderServiceArea>().AsNoTracking()
            .Where(a => a.ProviderId == providerId && a.IsActive)
            .Select(a => a.WardId)
            .OrderBy(wardId => wardId)
            .ToListAsync(ct);

    private async Task<List<DayView>> ReadLiveWeeklyAsync(long providerId, CancellationToken ct)
    {
        var rules = await db.Set<AvailabilityRule>().AsNoTracking()
            .Where(r => r.ProviderId == providerId && r.MemberUserId == null && r.IsActive)
            .ToListAsync(ct).ConfigureAwait(false);
        return WeeklyHours.ToDays(rules);
    }

    /// <summary>The live company details of a company provider; null for an individual provider.</summary>
    private async Task<DraftCompany?> ReadLiveCompanyAsync(Provider provider, CancellationToken ct)
    {
        if (provider.Type != ProviderType.Company)
        {
            return null;
        }

        var profile = await db.Set<CompanyProfile>().AsNoTracking()
            .FirstOrDefaultAsync(c => c.ProviderId == provider.Id, ct).ConfigureAwait(false);
        return profile is null
            ? null
            : new DraftCompany(profile.LegalName, profile.TradeName, profile.RegistrationNo, profile.PanVatNo,
                profile.OfficeAddressText, profile.OfficeWardId, profile.ContactPhone, profile.Email,
                profile.RepresentativeTitle, provider.ProfilePhotoFileId);
    }
}
