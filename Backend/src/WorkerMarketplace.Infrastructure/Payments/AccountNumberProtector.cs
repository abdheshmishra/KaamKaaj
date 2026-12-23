using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Infrastructure.Payments;

/// <summary>
/// AES-256-GCM with .NET's built-in implementation (D-104). Stored as version byte, 12-byte nonce, 16-byte tag, then
/// the encrypted digits. The key is <c>Payments:AccountKey</c>: 32 bytes, base64.
/// </summary>
internal sealed class AccountNumberProtector(IConfiguration configuration) : IAccountNumberProtector
{
    private const byte Version = 1;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private static readonly byte[] Context = Encoding.ASCII.GetBytes("workermarketplace:payout-account:v1");

    public byte[] Protect(string accountNumber)
    {
        ArgumentException.ThrowIfNullOrEmpty(accountNumber);
        var plain = Encoding.UTF8.GetBytes(accountNumber);
        var output = new byte[1 + NonceSize + TagSize + plain.Length];
        output[0] = Version;
        var nonce = output.AsSpan(1, NonceSize);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(Key(), TagSize);
        aes.Encrypt(nonce, plain, output.AsSpan(1 + NonceSize + TagSize), output.AsSpan(1 + NonceSize, TagSize), Context);
        CryptographicOperations.ZeroMemory(plain);
        return output;
    }

    public string Unprotect(byte[] protectedNumber)
    {
        ArgumentNullException.ThrowIfNull(protectedNumber);
        if (protectedNumber.Length <= 1 + NonceSize + TagSize || protectedNumber[0] != Version)
        {
            throw new CryptographicException("Unknown payout account number format.");
        }

        var plain = new byte[protectedNumber.Length - 1 - NonceSize - TagSize];
        using var aes = new AesGcm(Key(), TagSize);
        aes.Decrypt(protectedNumber.AsSpan(1, NonceSize), protectedNumber.AsSpan(1 + NonceSize + TagSize),
            protectedNumber.AsSpan(1 + NonceSize, TagSize), plain, Context);
        return Encoding.UTF8.GetString(plain);
    }

    private byte[] Key()
    {
        var text = configuration["Payments:AccountKey"];
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException(
                "Payments:AccountKey is not set. Add a 32-byte base64 key with dotnet user-secrets (never in Git).");
        }

        var key = Convert.FromBase64String(text);
        return key.Length == 32
            ? key
            : throw new InvalidOperationException("Payments:AccountKey must be 32 bytes (base64).");
    }
}
