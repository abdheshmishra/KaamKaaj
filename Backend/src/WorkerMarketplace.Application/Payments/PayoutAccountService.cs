using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Payments.Contracts;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Payments;

/// <summary>
/// Where a provider's payouts go (FR-PAY-015, FR-PAY-020, D-108). The number is encrypted before it is saved and only
/// the last 4 digits are ever shown. Every new or changed account waits for an admin's review (step 9.6) and payouts
/// are held meanwhile; the Active account stays in use until the new one is accepted.
/// </summary>
public sealed class PayoutAccountService(
    IAppDbContext db,
    CurrentProviderLookup providers,
    IBookingCalendar calendar,
    IAccountNumberProtector protector,
    AuditTrail audit,
    ICurrentUser currentUser)
{
    public async Task<PayoutAccountView> GetAsync(CancellationToken ct)
    {
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        var view = await ViewAsync(provider.Id, ct).ConfigureAwait(false);
        return view.Active is null && view.Pending is null && view.LastRejected is null
            ? throw new AppException(ErrorKind.NotFound, PaymentErrors.PayoutAccountMissing,
                "Add an account so we can send your payouts.")
            : view;
    }

    public async Task<PayoutAccountSaved> SaveAsync(PayoutAccountInput input, string? ifMatch, string? ifNoneMatch,
        string language, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        var number = input.AccountNumber!.Trim();
        var holder = input.AccountHolderName!.Trim();
        var verifiedName = await VerifiedNameAsync(provider, ct).ConfigureAwait(false);
        var mismatch = verifiedName is not null && !SameName(holder, verifiedName);
        var account = new PayoutAccount
        {
            ProviderId = provider.Id,
            Method = Enum.Parse<PayoutMethod>(input.Method!, ignoreCase: true),
            AccountHolderName = holder,
            BankOrWalletName = input.BankOrWalletName!.Trim(),
            BranchName = string.IsNullOrWhiteSpace(input.BranchName) ? null : input.BranchName.Trim(),
            AccountNumberEncrypted = protector.Protect(number),
            AccountNumberLast4 = number[^4..],
            HolderNameMismatch = mismatch,
            Status = PayoutAccountStatus.PendingReview,
        };

        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            await calendar.LockProviderAsync(provider.Id, token).ConfigureAwait(false);
            var current = await db.Set<PayoutAccount>()
                .Where(a => a.ProviderId == provider.Id
                            && (a.Status == PayoutAccountStatus.Active || a.Status == PayoutAccountStatus.PendingReview))
                .ToListAsync(token).ConfigureAwait(false);
            if (current.Count == 0)
            {
                if (Concurrency.Normalise(ifNoneMatch ?? "") != "*")
                {
                    throw string.IsNullOrWhiteSpace(ifMatch)
                        ? new AppException(ErrorKind.PreconditionRequired, ErrorCodes.PreconditionRequired,
                            "The first account needs If-None-Match: *.")
                        : Concurrency.Changed();
                }
            }
            else
            {
                Concurrency.Require(ifMatch, ETagOf(current));
            }

            // An earlier change still waiting for review is replaced by this one.
            foreach (var waiting in current.Where(a => a.Status == PayoutAccountStatus.PendingReview))
            {
                waiting.Status = PayoutAccountStatus.Replaced;
            }

            db.Set<PayoutAccount>().Add(account);
            audit.Add("payout-account.change", nameof(PayoutAccount), account.PublicId.ToString(), currentUser.UserId,
                currentUser.Role ?? "Provider",
                after: new
                {
                    Method = account.Method.ToString(), account.BankOrWalletName, Last4 = account.AccountNumberLast4,
                    account.HolderNameMismatch,
                });
            await db.SaveChangesOrFailIfChangedAsync(token).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        var view = await ViewAsync(provider.Id, ct).ConfigureAwait(false);
        return new PayoutAccountSaved(Masked(account),
            LocalText.Pick(language, "We'll check this account before your next payout. Payouts are held until then.",
                "अर्को भुक्तानीअघि हामी यो खाता जाँच गर्छौं। त्यतिन्जेल भुक्तानी रोकिन्छ।")!,
            mismatch
                ? LocalText.Pick(language, "This name doesn't match your verified name.",
                    "यो नाम तपाईंको प्रमाणित नामसँग मिल्दैन।")
                : null)
        {
            Etag = view.Etag,
        };
    }

    private async Task<PayoutAccountView> ViewAsync(long providerId, CancellationToken ct)
    {
        var rows = await db.Set<PayoutAccount>().AsNoTracking().Where(a => a.ProviderId == providerId)
            .OrderByDescending(a => a.Id).ToListAsync(ct).ConfigureAwait(false);
        var active = rows.FirstOrDefault(a => a.Status == PayoutAccountStatus.Active);
        var pending = rows.FirstOrDefault(a => a.Status == PayoutAccountStatus.PendingReview);
        var latest = rows.FirstOrDefault(a => a.Status != PayoutAccountStatus.Replaced);
        var rejected = latest?.Status == PayoutAccountStatus.Rejected ? latest : null;
        var current = rows.Where(a => a.Status is PayoutAccountStatus.Active or PayoutAccountStatus.PendingReview).ToList();
        string? reason = null;
        if (rejected is not null)
        {
            // The reviewer's reason is kept on the audit row (step 9.6) and shown to the provider.
            var key = rejected.PublicId.ToString();
            reason = await db.Set<AuditLog>().AsNoTracking()
                .Where(a => a.Action == "payout-account.reject" && a.EntityId == key)
                .OrderByDescending(a => a.Id).Select(a => a.Note).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        }

        return new PayoutAccountView(active is null ? null : Masked(active), pending is null ? null : Masked(pending),
            rejected is null ? null : Masked(rejected) with { RejectionReason = reason })
        {
            Etag = current.Count == 0 ? null : ETagOf(current),
        };
    }

    private static string ETagOf(IEnumerable<PayoutAccount> current) =>
        Concurrency.ListETag(current.Select(a => (a.Id, a.RowVersion)));

    private static MaskedPayoutAccount Masked(PayoutAccount a) =>
        new(a.PublicId, a.Method.ToString(), a.AccountHolderName, a.BankOrWalletName, a.BranchName,
            "•••• " + a.AccountNumberLast4, a.Status.ToString(), a.HolderNameMismatch);

    /// <summary>The verified legal name: the worker's, or the company's legal name.</summary>
    private async Task<string?> VerifiedNameAsync(Provider provider, CancellationToken ct) =>
        provider.Type == ProviderType.Company
            ? await db.Set<CompanyProfile>().AsNoTracking().Where(c => c.ProviderId == provider.Id)
                .Select(c => c.LegalName).FirstOrDefaultAsync(ct).ConfigureAwait(false)
            : await db.Set<WorkerProfile>().AsNoTracking().Where(w => w.UserId == provider.OwnerUserId)
                .Select(w => w.LegalFullName).FirstOrDefaultAsync(ct).ConfigureAwait(false);

    private static bool SameName(string a, string b) =>
        string.Equals(Normalise(a), Normalise(b), StringComparison.OrdinalIgnoreCase);

    private static string Normalise(string name) =>
        string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}
