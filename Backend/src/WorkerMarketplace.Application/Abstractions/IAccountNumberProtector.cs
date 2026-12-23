namespace WorkerMarketplace.Application.Abstractions;

/// <summary>
/// Encrypts payout account numbers before they are stored (NFR-SEC-006). The key lives outside the database
/// (<c>Payments:AccountKey</c> in user-secrets / the host's secret store), never in Git.
/// </summary>
public interface IAccountNumberProtector
{
    byte[] Protect(string accountNumber);

    string Unprotect(byte[] protectedNumber);
}
