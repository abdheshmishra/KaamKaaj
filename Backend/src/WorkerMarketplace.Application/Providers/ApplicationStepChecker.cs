using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// Works out what each sign-up step still needs. Rules that can change after a step was saved (age, current price
/// ranges, enabled areas) are checked again here, so submit and review always see the current answer.
/// </summary>
public sealed class ApplicationStepChecker(IAppDbContext db, IClock clock)
{
    private const string Missing = "MISSING";

    /// <summary>A document was rejected by the reviewer and must be sent again.</summary>
    internal const string RejectedDocument = "REJECTED_DOCUMENT";

    internal async Task AddProblemsAsync(ApplicationType type, ApplicationSnapshot snapshot, CancellationToken ct)
    {
        foreach (var step in ApplicationSteps.For(type))
        {
            snapshot.Problems[step] = await ProblemsOfStepAsync(step, type, snapshot, ct).ConfigureAwait(false);
        }
    }

    private async Task<List<string>> ProblemsOfStepAsync(string step, ApplicationType type, ApplicationSnapshot snapshot,
        CancellationToken ct)
    {
        switch (step)
        {
            case ApplicationSteps.Personal:
                return PersonalProblems(type, snapshot.Personal);
            case ApplicationSteps.Documents:
                return IdentityDocumentProblems(snapshot.Documents);
            case ApplicationSteps.CompanyDocuments:
                return DocumentProblems(snapshot.Documents, RequiredDocuments.CompanyTypes, hasIdPair: true,
                    RequiredDocuments.CompanyTypes);
            case ApplicationSteps.Services:
                return ServiceProblems(type, snapshot);
            case ApplicationSteps.Rates:
                return RateProblems(snapshot);
            case ApplicationSteps.Areas:
                return await AreaProblemsAsync(snapshot.WardIds, ct).ConfigureAwait(false);
            case ApplicationSteps.Availability:
                return snapshot.Weekly.Any(d => d.Ranges.Count > 0) ? [] : [Missing];
            case ApplicationSteps.Company:
                return snapshot.Company is null ? [Missing] : [];
            default:
                return [];
        }
    }

    private List<string> PersonalProblems(ApplicationType type, DraftPersonal? personal)
    {
        if (personal is null || (type == ApplicationType.Individual && personal.PhotoFileId is null))
        {
            return [Missing];
        }

        return NepalCalendar.IsUnder18(personal.DateOfBirth, NepalCalendar.Today(clock)) ? ["AGE_UNDER_18"] : [];
    }

    /// <summary>Both sides of one ID (citizenship or national ID) and a selfie.</summary>
    private static List<string> IdentityDocumentProblems(List<KycDocument> documents)
    {
        bool Has(KycDocumentType documentType) => documents.Any(d => d.DocumentType == documentType);

        var hasIdPair = (Has(KycDocumentType.CitizenshipFront) && Has(KycDocumentType.CitizenshipBack))
                        || (Has(KycDocumentType.NationalIdFront) && Has(KycDocumentType.NationalIdBack));
        return DocumentProblems(documents, [KycDocumentType.Selfie], hasIdPair, RequiredDocuments.IdentityTypes);
    }

    private static List<string> DocumentProblems(List<KycDocument> documents, KycDocumentType[] required, bool hasIdPair,
        KycDocumentType[] stepTypes)
    {
        if (!hasIdPair || required.Any(t => documents.All(d => d.DocumentType != t)))
        {
            return [Missing];
        }

        var anyRejected = documents.Any(d => stepTypes.Contains(d.DocumentType)
                                             && d.ReviewStatus == KycReviewStatus.Rejected);
        return anyRejected ? [RejectedDocument] : [];
    }

    private static List<string> ServiceProblems(ApplicationType type, ApplicationSnapshot snapshot)
    {
        if (snapshot.Services.Count == 0 || (type == ApplicationType.Individual && snapshot.ExperienceYears is null))
        {
            return [Missing];
        }

        return snapshot.Services.Any(s => !s.IsActive) ? ["SERVICE_INACTIVE"] : [];
    }

    /// <summary>
    /// Nothing can be priced until services are chosen; a provider offering only quotation services then has
    /// nothing to fill in.
    /// </summary>
    private static List<string> RateProblems(ApplicationSnapshot snapshot)
    {
        var fixedPrice = snapshot.Services.Where(s => ServicePricing.IsFixedPrice(s.BookingMode)).ToList();
        var anyRateMissing = fixedPrice.Any(s => !snapshot.Rates.TryGetValue(s.Id, out var rate) || rate.Rate is null);
        if (snapshot.Services.Count == 0 || anyRateMissing)
        {
            return [Missing];
        }

        var anyOutOfRange = fixedPrice.Any(s => ServicePricing.IsOutsideRange(snapshot.Rates[s.Id].Rate, s));
        return anyOutOfRange ? [ProviderErrors.RateOutOfRange] : [];
    }

    private async Task<List<string>> AreaProblemsAsync(List<int> wardIds, CancellationToken ct)
    {
        if (wardIds.Count == 0)
        {
            return [Missing];
        }

        var enabledCount = await db.Set<Ward>()
            .CountAsync(w => wardIds.Contains(w.Id) && w.IsEnabled, ct).ConfigureAwait(false);
        return enabledCount != wardIds.Count ? ["AREA_NOT_ENABLED"] : [];
    }
}
