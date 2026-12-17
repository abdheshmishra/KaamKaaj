using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Files.Contracts;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>Builds the applicant's view of an application, including the state of each step and earlier rounds.</summary>
public sealed class ApplicationViewBuilder(IAppDbContext db, ApplicationSnapshotReader snapshots, FileService files,
    IOptions<TermsOptions> terms)
{
    /// <summary>Safety limit when following the chain of earlier rounds.</summary>
    private const int MaxHistoryRounds = 50;

    public async Task<ApplicationView> BuildAsync(ProviderApplication application, CancellationToken ct)
    {
        var snapshot = await snapshots.ReadAsync(application, ct).ConfigureAwait(false);
        var filesById = await LoadFilesAsync(snapshot, ct).ConfigureAwait(false);
        var company = application.Type == ApplicationType.Company
            ? snapshot.Provider
            : await FindProviderAsync(application.CompanyProviderId, ct).ConfigureAwait(false);
        var previousId = await FindPublicIdAsync(application.PreviousApplicationId, ct).ConfigureAwait(false);
        var reapplyAllowedFrom = application.Status == ApplicationStatus.Rejected
            ? snapshot.Provider?.ReapplyAllowedAfter
            : null;
        var history = await HistoryAsync(application, ct).ConfigureAwait(false);

        return new ApplicationView(application.PublicId, application.Type, application.Status, application.CurrentStep,
            snapshot.Provider?.PublicId, company?.PublicId, previousId, StepStates(application.Type, snapshot),
            application.SubmittedAt, Decision(application), reapplyAllowedFrom, Data(snapshot, filesById),
            snapshot.IsReReview, history)
        {
            Etag = Concurrency.ETag(application.RowVersion),
            ProviderAgreementVersion = terms.Value.ProviderAgreementVersion,
        };
    }

    /// <summary>The documents, the photo and the logo of this application, by internal file id.</summary>
    private async Task<Dictionary<long, StoredFile>> LoadFilesAsync(ApplicationSnapshot snapshot, CancellationToken ct)
    {
        var fileIds = snapshot.Documents.Select(d => d.FileId).ToList();
        if (snapshot.Personal?.PhotoFileId is { } photoId)
        {
            fileIds.Add(photoId);
        }

        if (snapshot.Company?.LogoFileId is { } logoId)
        {
            fileIds.Add(logoId);
        }

        return await db.Set<StoredFile>().AsNoTracking()
            .Where(f => fileIds.Contains(f.Id))
            .ToDictionaryAsync(f => f.Id, ct).ConfigureAwait(false);
    }

    private async Task<Provider?> FindProviderAsync(long? providerId, CancellationToken ct) =>
        providerId is { } id
            ? await db.Set<Provider>().AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct).ConfigureAwait(false)
            : null;

    private async Task<Guid?> FindPublicIdAsync(long? applicationId, CancellationToken ct) =>
        applicationId is { } id
            ? await db.Set<ProviderApplication>().AsNoTracking()
                .Where(a => a.Id == id)
                .Select(a => (Guid?)a.PublicId)
                .FirstOrDefaultAsync(ct).ConfigureAwait(false)
            : null;

    private ApplicationData Data(ApplicationSnapshot snapshot, Dictionary<long, StoredFile> filesById)
    {
        var personal = snapshot.Personal is { } entered
            ? new PersonalView(entered.LegalFullName, entered.DateOfBirth, entered.Gender,
                LinkFor(entered.PhotoFileId, filesById), entered.AddressText, entered.HomeWardId,
                entered.EmergencyContactName, entered.EmergencyContactPhone, entered.EmergencyContactRelation)
            : null;
        var documents = snapshot.Documents
            .Select(d => new DocumentView(d.DocumentType,
                filesById.TryGetValue(d.FileId, out var file) ? file.PublicId : Guid.Empty,
                d.ReviewStatus, d.DocumentNumber, d.IssueDistrictId))
            .ToList();
        var services = snapshot.Services.Select(s => new ServiceView(s.PublicId, s.NameEn)).ToList();
        var company = snapshot.Company is { } details
            ? new CompanyView(details.LegalName, details.TradeName, details.RegistrationNo, details.PanVatNo,
                details.OfficeAddressText, details.OfficeWardId, details.ContactPhone, details.Email,
                details.RepresentativeTitle, LinkFor(details.LogoFileId, filesById))
            : null;

        return new ApplicationData(personal, documents, services, snapshot.ExperienceYears, Rates(snapshot),
            snapshot.WardIds, snapshot.Weekly, company);
    }

    /// <summary>One entry per fixed-price service; a service without a rate yet shows an empty rate.</summary>
    private static List<RateView> Rates(ApplicationSnapshot snapshot) =>
        snapshot.Services
            .Where(s => ServicePricing.IsFixedPrice(s.BookingMode))
            .Select(s => snapshot.Rates.TryGetValue(s.Id, out var rate)
                ? new RateView(s.PublicId, rate.Rate, rate.Status)
                : new RateView(s.PublicId, null, RateStatus.Active))
            .ToList();

    private static List<StepState> StepStates(ApplicationType type, ApplicationSnapshot snapshot) =>
        ApplicationSteps.For(type)
            .Select(step => new StepState(step, snapshot.Problems[step] switch
            {
                [] => "Complete",
                var problems when problems.Contains(ApplicationStepChecker.RejectedDocument) => "ChangesRequested",
                _ => "Missing",
            }))
            .ToList();

    /// <summary>The staff decision, once there is one. The reviewer is never named to the applicant.</summary>
    private static ApplicationDecision? Decision(ProviderApplication application)
    {
        var decided = application.Status is ApplicationStatus.ChangesRequested or ApplicationStatus.Rejected
            or ApplicationStatus.Approved;
        return decided && application.ReviewedAt is not null
            ? new ApplicationDecision(application.Status, Reason: null, application.DecisionNote, application.ReviewedAt)
            : null;
    }

    /// <summary>Earlier rounds of this application, newest first (following PreviousApplicationId).</summary>
    private async Task<List<ApplicationHistoryItem>> HistoryAsync(ProviderApplication application, CancellationToken ct)
    {
        var history = new List<ApplicationHistoryItem>();
        var previousId = application.PreviousApplicationId;
        while (previousId is { } id && history.Count < MaxHistoryRounds)
        {
            var round = await db.Set<ProviderApplication>().AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == id, ct).ConfigureAwait(false);
            if (round is null)
            {
                break;
            }

            history.Add(new ApplicationHistoryItem(round.PublicId, round.Status, round.SubmittedAt, round.ReviewedAt,
                round.DecisionNote));
            previousId = round.PreviousApplicationId;
        }

        return history;
    }

    /// <summary>A signed viewing link, only for files that passed the virus scan.</summary>
    private FileLink? LinkFor(long? fileId, Dictionary<long, StoredFile> filesById) =>
        fileId is { } id && filesById.TryGetValue(id, out var file) && file.ScanStatus == FileScanStatus.Clean
            ? files.Link(file)
            : null;
}
