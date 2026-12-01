using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

public sealed partial class ProviderApplications
{
    /// <summary>The values an application currently has (draft over live) and what is still missing per step.</summary>
    internal sealed class Snapshot
    {
        public Provider? Provider { get; init; }
        public bool IsReReview { get; init; }
        public DraftPersonal? Personal { get; init; }
        public List<KycDocument> Documents { get; init; } = [];
        public List<Service> Services { get; init; } = [];
        public int? ExperienceYears { get; init; }
        public Dictionary<int, (decimal? Rate, RateStatus Status)> Rates { get; init; } = [];
        public List<int> WardIds { get; init; } = [];
        public List<DayView> Weekly { get; init; } = [];
        public DraftCompany? Company { get; init; }
        public Dictionary<string, List<string>> Problems { get; } = [];
    }

    internal async Task<Snapshot> SnapshotAsync(ProviderApplication a, CancellationToken ct)
    {
        var provider = a.ProviderId is { } pid
            ? await db.Set<Provider>().AsNoTracking().FirstOrDefaultAsync(p => p.Id == pid, ct).ConfigureAwait(false)
            : null;
        var draft = Draft(a);
        var worker = await db.Set<WorkerProfile>().AsNoTracking().FirstOrDefaultAsync(w => w.UserId == a.ApplicantUserId, ct)
            .ConfigureAwait(false);

        var personal = draft.Personal ?? (worker is null ? null : new DraftPersonal(worker.LegalFullName, worker.DateOfBirth,
            worker.Gender, a.Type == ApplicationType.Individual ? provider?.ProfilePhotoFileId : null, worker.AddressText,
            worker.HomeWardId, worker.EmergencyContactName, worker.EmergencyContactPhone, worker.EmergencyContactRelation));

        var documents = await db.Set<KycDocument>().AsNoTracking().Where(d => d.ApplicationId == a.Id && d.IsActive).OrderBy(d => d.Id)
            .ToListAsync(ct).ConfigureAwait(false);

        List<Service> services = [];
        Dictionary<int, (decimal?, RateStatus)> rates = [];
        List<int> wards = [];
        List<DayView> weekly = [];
        DraftCompany? company = draft.Company;
        if (provider is not null)
        {
            var live = await db.Set<ProviderService>().AsNoTracking().Where(s => s.ProviderId == provider.Id).ToListAsync(ct).ConfigureAwait(false);
            if (draft.ServiceIds is { } draftIds)
            {
                services = await db.Set<Service>().AsNoTracking().Where(s => draftIds.Contains(s.PublicId)).ToListAsync(ct).ConfigureAwait(false);
            }
            else
            {
                var activeIds = live.Where(s => s.IsActive).Select(s => s.ServiceId).ToList();
                services = await db.Set<Service>().AsNoTracking().Where(s => activeIds.Contains(s.Id)).ToListAsync(ct).ConfigureAwait(false);
            }

            rates = live.ToDictionary(s => s.ServiceId, s => (s.Rate, s.RateStatus));
            foreach (var (servicePublicId, rate) in draft.Rates ?? [])
            {
                if (services.FirstOrDefault(s => s.PublicId == servicePublicId) is { } svc)
                {
                    rates[svc.Id] = (rate, RateStatus.Active);
                }
            }

            wards = draft.WardIds ?? await db.Set<ProviderServiceArea>().AsNoTracking().Where(w => w.ProviderId == provider.Id && w.IsActive)
                .Select(w => w.WardId).OrderBy(w => w).ToListAsync(ct).ConfigureAwait(false);
            weekly = draft.Weekly ?? (await db.Set<AvailabilityRule>().AsNoTracking()
                    .Where(r => r.ProviderId == provider.Id && r.MemberUserId == null && r.IsActive).ToListAsync(ct).ConfigureAwait(false))
                .GroupBy(r => (int)r.DayOfWeek).OrderBy(g => g.Key)
                .Select(g => new DayView(g.Key, g.OrderBy(r => r.StartLocalTime)
                    .Select(r => new RangeView(r.StartLocalTime.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture), r.EndLocalTime.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture))).ToList()))
                .ToList();

            if (company is null && provider.Type == ProviderType.Company)
            {
                var c = await db.Set<CompanyProfile>().AsNoTracking().FirstOrDefaultAsync(x => x.ProviderId == provider.Id, ct).ConfigureAwait(false);
                company = c is null ? null : new DraftCompany(c.LegalName, c.TradeName, c.RegistrationNo, c.PanVatNo, c.OfficeAddressText,
                    c.OfficeWardId, c.ContactPhone, c.Email, c.RepresentativeTitle, provider.ProfilePhotoFileId);
            }
        }

        var snapshot = new Snapshot
        {
            Provider = provider, IsReReview = await IsReReviewAsync(a, ct).ConfigureAwait(false), Personal = personal,
            Documents = documents, Services = services, ExperienceYears = draft.ExperienceYears ?? worker?.ExperienceYears,
            Rates = rates, WardIds = wards, Weekly = weekly, Company = company,
        };
        await FindProblemsAsync(a, snapshot, ct).ConfigureAwait(false);
        return snapshot;
    }

    /// <summary>What each step still needs (empty = complete). Also re-checks age, price ranges and enabled areas.</summary>
    private async Task FindProblemsAsync(ProviderApplication a, Snapshot s, CancellationToken ct)
    {
        foreach (var step in StepsFor(a.Type))
        {
            var problems = new List<string>();
            switch (step)
            {
                case Steps.Personal:
                    if (s.Personal is null || (a.Type == ApplicationType.Individual && s.Personal.PhotoFileId is null))
                    {
                        problems.Add("MISSING");
                    }
                    else if (s.Personal.DateOfBirth.AddYears(18) > TodayInNepal)
                    {
                        problems.Add("AGE_UNDER_18");
                    }

                    break;

                case Steps.Documents:
                    DocumentProblems(s.Documents, problems, [KycDocumentType.Selfie],
                        hasIdPair: s.Documents.Any(d => d.DocumentType == KycDocumentType.CitizenshipFront) && s.Documents.Any(d => d.DocumentType == KycDocumentType.CitizenshipBack)
                                   || s.Documents.Any(d => d.DocumentType == KycDocumentType.NationalIdFront) && s.Documents.Any(d => d.DocumentType == KycDocumentType.NationalIdBack),
                        IdTypes);
                    break;

                case Steps.CompanyDocuments:
                    DocumentProblems(s.Documents, problems, CompanyDocTypes, hasIdPair: true, CompanyDocTypes);
                    break;

                case Steps.Services:
                    if (s.Services.Count == 0 || (a.Type == ApplicationType.Individual && s.ExperienceYears is null))
                    {
                        problems.Add("MISSING");
                    }
                    else if (s.Services.Any(x => !x.IsActive))
                    {
                        problems.Add("SERVICE_INACTIVE");
                    }

                    break;

                case Steps.Rates:
                    var fixedPrice = s.Services.Where(x => IsFixedPrice(x.BookingMode)).ToList();
                    // Nothing to price until services are chosen; quotation-only providers then have nothing to fill in.
                    if (s.Services.Count == 0 || fixedPrice.Any(x => !s.Rates.TryGetValue(x.Id, out var r) || r.Rate is null))
                    {
                        problems.Add("MISSING");
                    }
                    else if (fixedPrice.Any(x => s.Rates[x.Id].Rate < x.MinPrice || s.Rates[x.Id].Rate > x.MaxPrice))
                    {
                        problems.Add(RateOutOfRange);
                    }

                    break;

                case Steps.Areas:
                    if (s.WardIds.Count == 0)
                    {
                        problems.Add("MISSING");
                    }
                    else if (await db.Set<Ward>().CountAsync(w => s.WardIds.Contains(w.Id) && w.IsEnabled, ct).ConfigureAwait(false) != s.WardIds.Count)
                    {
                        problems.Add("AREA_NOT_ENABLED");
                    }

                    break;

                case Steps.Availability:
                    if (!s.Weekly.Any(d => d.Ranges.Count > 0))
                    {
                        problems.Add("MISSING");
                    }

                    break;

                case Steps.Company:
                    if (s.Company is null)
                    {
                        problems.Add("MISSING");
                    }

                    break;
            }

            s.Problems[step] = problems;
        }
    }

    private static void DocumentProblems(List<KycDocument> documents, List<string> problems, KycDocumentType[] required,
        bool hasIdPair, KycDocumentType[] stepTypes)
    {
        if (!hasIdPair || required.Any(t => documents.All(d => d.DocumentType != t)))
        {
            problems.Add("MISSING");
        }
        else if (documents.Any(d => stepTypes.Contains(d.DocumentType) && d.ReviewStatus == KycReviewStatus.Rejected))
        {
            problems.Add("REJECTED_DOCUMENT");
        }
    }

    private async Task<ApplicationView> ViewAsync(ProviderApplication a, CancellationToken ct)
    {
        var s = await SnapshotAsync(a, ct).ConfigureAwait(false);

        var fileIds = s.Documents.Select(d => d.FileId).ToList();
        if (s.Personal?.PhotoFileId is { } photo)
        {
            fileIds.Add(photo);
        }

        if (s.Company?.LogoFileId is { } logo)
        {
            fileIds.Add(logo);
        }

        var filesById = await db.Set<StoredFile>().AsNoTracking().Where(f => fileIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, ct)
            .ConfigureAwait(false);
        var company = a.Type == ApplicationType.Company ? s.Provider : a.CompanyProviderId is { } cpid
            ? await db.Set<Provider>().AsNoTracking().FirstOrDefaultAsync(p => p.Id == cpid, ct).ConfigureAwait(false)
            : null;
        var previous = a.PreviousApplicationId is { } prevId
            ? await db.Set<ProviderApplication>().AsNoTracking().Where(p => p.Id == prevId).Select(p => (Guid?)p.PublicId)
                .FirstOrDefaultAsync(ct).ConfigureAwait(false)
            : null;

        var data = new ApplicationData(
            s.Personal is { } p
                ? new PersonalView(p.LegalFullName, p.DateOfBirth, p.Gender, LinkFor(p.PhotoFileId, filesById), p.AddressText, p.HomeWardId,
                    p.EmergencyContactName, p.EmergencyContactPhone, p.EmergencyContactRelation)
                : null,
            s.Documents.Select(d => new DocumentView(d.DocumentType, filesById.TryGetValue(d.FileId, out var f) ? f.PublicId : Guid.Empty,
                d.ReviewStatus, d.DocumentNumber, d.IssueDistrictId)).ToList(),
            s.Services.Select(x => new ServiceView(x.PublicId, x.NameEn)).ToList(),
            s.ExperienceYears,
            s.Services.Where(x => IsFixedPrice(x.BookingMode))
                .Select(x => s.Rates.TryGetValue(x.Id, out var r) ? new RateView(x.PublicId, r.Rate, r.Status) : new RateView(x.PublicId, null, RateStatus.Active))
                .ToList(),
            s.WardIds,
            s.Weekly,
            s.Company is { } c
                ? new CompanyView(c.LegalName, c.TradeName, c.RegistrationNo, c.PanVatNo, c.OfficeAddressText, c.OfficeWardId, c.ContactPhone,
                    c.Email, c.RepresentativeTitle, LinkFor(c.LogoFileId, filesById))
                : null);

        var steps = StepsFor(a.Type).Select(step => new StepState(step, s.Problems[step] switch
        {
            [] => "Complete",
            var list when list.Contains("REJECTED_DOCUMENT") => "ChangesRequested",
            _ => "Missing",
        })).ToList();

        var decision = a.Status is ApplicationStatus.ChangesRequested or ApplicationStatus.Rejected or ApplicationStatus.Approved
                       && a.ReviewedAtUtc is not null
            ? new ApplicationDecision(a.Status, Reason: null, a.DecisionNote, a.ReviewedAtUtc) // reviewer is never named
            : null;

        return new ApplicationView(a.PublicId, a.Type, a.Status, a.CurrentStep, s.Provider?.PublicId, company?.PublicId, previous, steps,
            a.SubmittedAtUtc, decision, a.Status == ApplicationStatus.Rejected ? s.Provider?.ReapplyAllowedAfterUtc : null, data,
            s.IsReReview, await HistoryAsync(a, ct).ConfigureAwait(false))
        {
            Etag = Concurrency.ETag(a.RowVersion),
        };
    }

    /// <summary>Earlier rounds of this application, newest first (via PreviousApplicationId).</summary>
    private async Task<List<ApplicationHistoryItem>> HistoryAsync(ProviderApplication a, CancellationToken ct)
    {
        var history = new List<ApplicationHistoryItem>();
        var previousId = a.PreviousApplicationId;
        while (previousId is { } id && history.Count < 50)
        {
            var round = await db.Set<ProviderApplication>().AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct).ConfigureAwait(false);
            if (round is null)
            {
                break;
            }

            history.Add(new ApplicationHistoryItem(round.PublicId, round.Status, round.SubmittedAtUtc, round.ReviewedAtUtc, round.DecisionNote));
            previousId = round.PreviousApplicationId;
        }

        return history;
    }
}
