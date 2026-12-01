using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// Creates and checks secrets. Codes and tokens are never stored: only an HMAC (codes, keyed by a server secret and
/// bound to phone + purpose) or a SHA-256 hash (random 256-bit refresh tokens) is kept (DATABASE_SCHEMA §1 "Secrets").
/// </summary>
public sealed class Secrets(IOptions<OtpOptions> otpOptions)
{
    private const string RefreshTokenPrefix = "rt_";

    public static string NewOtpCode() =>
        RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);

    public byte[] HashOtp(OtpPurpose purpose, string phoneE164, string code)
    {
        var key = Encoding.UTF8.GetBytes(otpOptions.Value.HashKey);
        return HMACSHA256.HashData(key, Encoding.UTF8.GetBytes($"{purpose}|{phoneE164}|{code}"));
    }

    public bool OtpMatches(byte[] storedHash, OtpPurpose purpose, string phoneE164, string code) =>
        CryptographicOperations.FixedTimeEquals(storedHash, HashOtp(purpose, phoneE164, code));

    public static string NewRefreshToken() =>
        RefreshTokenPrefix + Base64Url(RandomNumberGenerator.GetBytes(32));

    public static byte[] HashToken(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    /// <summary>Converts Devanagari digits to ASCII so either digit set is accepted (API_AUTH §1).</summary>
    public static string NormaliseDigits(string code)
    {
        var chars = code.Trim().ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] is >= '०' and <= '९')
            {
                chars[i] = (char)('0' + (chars[i] - '०'));
            }
        }

        return new string(chars);
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
