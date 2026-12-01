using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Companies;

/// <summary>
/// The company the signed-in company admin manages. Every company endpoint works only inside this company: asking
/// for another company's member or invitation answers "not found" and the attempt is written to the audit log.
/// </summary>
public sealed class CurrentCompanyLookup(ICurrentUser currentUser, CurrentProviderLookup providers, AuditTrail audit)
{
    public async Task<Provider> FindMyCompanyAsync(CancellationToken ct)
    {
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        return provider.Type == ProviderType.Company ? provider : throw AppException.NotFound();
    }

    /// <summary>Records that the caller asked for something belonging to another company, and answers 404.</summary>
    public async Task<AppException> DenyOtherCompanyAsync(string entityType, Guid entityId, CancellationToken ct)
    {
        await audit.RecordNowAsync("company.cross-company-denied", entityType, entityId.ToString(),
            currentUser.RequireUserId(), currentUser.Role ?? "CompanyAdmin", cancellationToken: ct)
            .ConfigureAwait(false);
        return AppException.NotFound();
    }
}
