using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// Which terms versions a user must accept, whether they have, and moving a new account to Active once the user has
/// a name, has accepted the current Terms and Privacy policy and has confirmed they are 18 or older.
/// </summary>
public sealed class AccountActivation(IAppDbContext db, IOptions<TermsOptions> terms)
{
    /// <summary>Document type → current version, e.g. <c>{ "Terms": "2026.1", "Privacy": "2026.1" }</c>.</summary>
    public IReadOnlyDictionary<string, string> RequiredVersions => new Dictionary<string, string>
    {
        [nameof(TermsDocumentType.Terms)] = terms.Value.TermsVersion,
        [nameof(TermsDocumentType.Privacy)] = terms.Value.PrivacyVersion,
    };

    public string CurrentVersionOf(TermsDocumentType documentType) => documentType switch
    {
        TermsDocumentType.Terms => terms.Value.TermsVersion,
        TermsDocumentType.Privacy => terms.Value.PrivacyVersion,
        _ => terms.Value.ProviderAgreementVersion,
    };

    /// <summary>
    /// True when the current Terms and Privacy versions are accepted and the age is confirmed.
    /// <paramref name="acceptedNow"/> are current documents accepted in this request and not saved yet.
    /// </summary>
    public async Task<bool> HasAcceptedCurrentTermsAsync(long userId, CancellationToken ct,
        IReadOnlyCollection<TermsDocumentType>? acceptedNow = null)
    {
        acceptedNow ??= [];
        var termsVersion = terms.Value.TermsVersion;
        var privacyVersion = terms.Value.PrivacyVersion;
        var acceptedBefore = await db.Set<TermsAcceptance>().AsNoTracking()
            .Where(t => t.UserId == userId
                        && ((t.DocumentType == TermsDocumentType.Terms && t.DocumentVersion == termsVersion)
                            || (t.DocumentType == TermsDocumentType.Privacy && t.DocumentVersion == privacyVersion)))
            .Select(t => t.DocumentType)
            .Distinct()
            .ToListAsync(ct).ConfigureAwait(false);

        var bothAccepted = acceptedBefore.Union(acceptedNow).Distinct().Count() == 2;
        var ageConfirmed = acceptedNow.Count > 0 || await HasConfirmedAgeAsync(userId, ct).ConfigureAwait(false);
        return bothAccepted && ageConfirmed;
    }

    public Task<bool> HasConfirmedAgeAsync(long userId, CancellationToken ct) =>
        db.Set<TermsAcceptance>().AsNoTracking().AnyAsync(t => t.UserId == userId && t.ConfirmedOver18, ct);

    /// <summary>PendingProfile → Active when everything is in. The caller saves.</summary>
    public async Task ActivateIfReadyAsync(User user, CancellationToken ct,
        IReadOnlyCollection<TermsDocumentType>? acceptedNow = null)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (user.Status != UserStatus.PendingProfile || string.IsNullOrWhiteSpace(user.FullName))
        {
            return;
        }

        if (await HasAcceptedCurrentTermsAsync(user.Id, ct, acceptedNow).ConfigureAwait(false))
        {
            user.Status = UserStatus.Active;
        }
    }
}
