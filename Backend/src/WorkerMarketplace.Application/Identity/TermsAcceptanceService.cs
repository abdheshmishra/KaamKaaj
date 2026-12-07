using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// POST /me/terms-acceptances: records that the user agreed to the current Terms and Privacy policy and is 18 or
/// older. Every acceptance is a new row; old ones are never changed.
/// </summary>
public sealed class TermsAcceptanceService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IRequestContext request,
    IClock clock,
    AccountActivation activation)
{
    public async Task<TermsAccepted> AcceptAsync(TermsAcceptanceRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var userId = currentUser.RequireUserId();
        var user = await db.Set<User>().FindAsync([userId], ct).ConfigureAwait(false)
                   ?? throw IdentityErrors.SignInRequired();
        var now = clock.UtcNow.UtcDateTime;
        var acceptedNow = new List<TermsDocumentType>();

        foreach (var document in input.Acceptances!)
        {
            var documentType = Enum.Parse<TermsDocumentType>(document.DocumentType!);
            if (document.DocumentVersion != activation.CurrentVersionOf(documentType))
            {
                throw IdentityErrors.TermsOutdated();
            }

            db.Set<TermsAcceptance>().Add(new TermsAcceptance
            {
                UserId = userId,
                DocumentType = documentType,
                DocumentVersion = document.DocumentVersion,
                ConfirmedOver18 = true,
                AcceptedAt = now,
                IpAddress = request.IpAddress is { Length: <= 45 } ip ? ip : null,
            });
            acceptedNow.Add(documentType);
        }

        await activation.ActivateIfReadyAsync(user, ct, acceptedNow).ConfigureAwait(false);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return new TermsAccepted(now, AccountRules.IsProfileComplete(user), user.Status);
    }
}
