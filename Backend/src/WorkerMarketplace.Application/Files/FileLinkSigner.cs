using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace WorkerMarketplace.Application.Files;

/// <summary>
/// Signs and reads the token inside a file link: file ID (16 bytes) + expiry ticks (8) + HMAC (16), base64url.
/// The signature means a link can't be forged or have its expiry changed.
/// </summary>
public sealed class FileLinkSigner(IOptions<FilesOptions> options)
{
    private const int PayloadLength = 24;
    private const int TokenLength = 40;
    private const int MaxTokenTextLength = 64;

    public string Sign(Guid fileId, DateTime expiresAtUtc)
    {
        var payload = new byte[PayloadLength];
        fileId.TryWriteBytes(payload.AsSpan(0, 16));
        BitConverter.TryWriteBytes(payload.AsSpan(16, 8), expiresAtUtc.Ticks);
        return Base64Url([.. payload, .. Mac(payload)]);
    }

    /// <summary>The file and expiry inside a genuine token; null for anything forged or malformed.</summary>
    public (Guid FileId, DateTime ExpiresAt)? Read(string token)
    {
        if (string.IsNullOrEmpty(token) || token.Length > MaxTokenTextLength)
        {
            return null;
        }

        var bytes = FromBase64Url(token);
        if (bytes is null || bytes.Length != TokenLength)
        {
            return null;
        }

        var expectedMac = Mac(bytes[..PayloadLength]);
        if (!CryptographicOperations.FixedTimeEquals(bytes.AsSpan(PayloadLength), expectedMac))
        {
            return null;
        }

        var fileId = new Guid(bytes.AsSpan(0, 16));
        var expiresAt = new DateTime(BitConverter.ToInt64(bytes, 16), DateTimeKind.Utc);
        return (fileId, expiresAt);
    }

    private byte[] Mac(byte[] payload)
    {
        var key = Encoding.UTF8.GetBytes("file-link|" + options.Value.LinkSigningKey);
        return HMACSHA256.HashData(key, payload)[..16];
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[]? FromBase64Url(string text)
    {
        var base64 = text.Replace('-', '+').Replace('_', '/');
        var padded = base64.PadRight(base64.Length + ((4 - (base64.Length % 4)) % 4), '=');
        try
        {
            return Convert.FromBase64String(padded);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
