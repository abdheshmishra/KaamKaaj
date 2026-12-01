using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// Creates and checks secrets. Codes and tokens are never stored: only an HMAC (codes, keyed by a server secret and
/// bound to phone + purpose) or a SHA-256 hash (random 256-bit refresh tokens) is kept.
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

    /// <summary>Staff set-up / reset link token (only its SHA-256 is stored).</summary>
    public static string NewPasswordLinkToken() => "pl_" + Base64Url(RandomNumberGenerator.GetBytes(32));

    /// <summary>Company invitation link token (only its SHA-256 is stored).</summary>
    public static string NewInvitationToken() => "inv_" + Base64Url(RandomNumberGenerator.GetBytes(32));

    /// <summary>
    /// Staff step-1 reference: user Id + expiry, signed with the server key so it can't be forged or changed.
    /// Format: <c>ch_</c> + base64url(userId 8 bytes, expiry ticks 8 bytes, HMAC 16 bytes).
    /// </summary>
    public string NewChallenge(long userId, DateTime expiresAtUtc)
    {
        var payload = new byte[16];
        BitConverter.TryWriteBytes(payload.AsSpan(0, 8), userId);
        BitConverter.TryWriteBytes(payload.AsSpan(8, 8), expiresAtUtc.Ticks);
        return "ch_" + Base64Url([.. payload, .. ChallengeMac(payload)]);
    }

    /// <summary>Returns the user Id if the challenge is genuine and not expired.</summary>
    public long? ReadChallenge(string? challenge, DateTime nowUtc)
    {
        if (challenge is null || !challenge.StartsWith("ch_", StringComparison.Ordinal) || challenge.Length > 100)
        {
            return null;
        }

        byte[] bytes;
        try
        {
            var text = challenge[3..].Replace('-', '+').Replace('_', '/');
            bytes = Convert.FromBase64String(text.PadRight(text.Length + ((4 - (text.Length % 4)) % 4), '='));
        }
        catch (FormatException)
        {
            return null;
        }

        if (bytes.Length != 32 || !CryptographicOperations.FixedTimeEquals(bytes.AsSpan(16), ChallengeMac(bytes[..16])))
        {
            return null;
        }

        var expires = new DateTime(BitConverter.ToInt64(bytes, 8), DateTimeKind.Utc);
        return expires > nowUtc ? BitConverter.ToInt64(bytes, 0) : null;
    }

    private byte[] ChallengeMac(byte[] payload)
    {
        var key = Encoding.UTF8.GetBytes("staff-challenge|" + otpOptions.Value.HashKey);
        return HMACSHA256.HashData(key, payload)[..16];
    }

    public static byte[] HashToken(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    /// <summary>Converts Devanagari digits to ASCII so either digit set is accepted.</summary>
    public static string NormaliseDigits(string code)
    {
        var chars = code.Trim().ToCharArray();
        for (var index = 0; index < chars.Length; index++)
        {
            if (chars[index] is >= '०' and <= '९')
            {
                chars[index] = (char)('0' + (chars[index] - '०'));
            }
        }

        return new string(chars);
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
