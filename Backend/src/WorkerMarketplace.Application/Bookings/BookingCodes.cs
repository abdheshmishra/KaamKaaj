using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>
/// The customer's arrival and completion codes. A code is kept twice: encrypted, so the customer's app can show it
/// again, and as an HMAC, to check what the worker types. Both keys come from the server's code secret
/// (<c>Otp:HashKey</c>). Codes are never logged and never shown to the provider side.
/// </summary>
public sealed class BookingCodes(IAppDbContext db, IOptions<OtpOptions> options, Communication.OutboxWriter outbox)
{
    private const int NonceSize = 12;
    private const int TagSize = 16;

    /// <summary>
    /// Replaces any live code for this purpose with a new one. Call inside the booking's transaction; the new row is
    /// saved with the booking, with a `booking.code-issued` event so the customer's open screen can show it at once
    /// (`OtpIssued`, customer only; the event never holds the code — D-097).
    /// </summary>
    public async Task IssueAsync(Booking booking, BookingCodePurpose purpose, DateTime now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(booking);
        await InvalidateAsync(booking.Id, purpose, now, ct).ConfigureAwait(false);
        var code = Secrets.NewOtpCode();
        var expiresAt = now.AddSeconds(options.Value.ExpirySeconds);
        outbox.Add("booking.code-issued", new
        {
            bookingId = booking.PublicId,
            purpose = purpose.ToString(),
            expiresAtUtc = DateTime.SpecifyKind(expiresAt, DateTimeKind.Utc),
        }, $"booking.code-issued:{booking.PublicId:N}:{purpose}:{Guid.CreateVersion7():N}");
        db.Set<BookingOtp>().Add(new BookingOtp
        {
            BookingId = booking.Id,
            Purpose = purpose,
            CodeEncrypted = Encrypt(code),
            CodeHash = Hash(booking.Id, purpose, code),
            ExpiresAt = expiresAt,
            MaxAttempts = (byte)options.Value.MaxAttempts,
        });
    }

    /// <summary>Ends the live code for this purpose, if any (e.g. the customer confirmed in the app).</summary>
    public Task InvalidateAsync(long bookingId, BookingCodePurpose purpose, DateTime now, CancellationToken ct) =>
        db.Set<BookingOtp>()
            .Where(o => o.BookingId == bookingId && o.Purpose == purpose && o.ConsumedAt == null
                        && o.InvalidatedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(o => o.InvalidatedAt, now), ct);

    /// <summary>
    /// Checks the code the worker typed and returns the live code row when it is right. A wrong code is counted at
    /// once (outside the booking's transaction, so the count stays even though the request fails); the last allowed
    /// wrong try locks the code.
    /// </summary>
    public async Task<BookingOtp> CheckAsync(long bookingId, BookingCodePurpose purpose, string typedCode,
        DateTime now, CancellationToken ct)
    {
        var latest = await db.Set<BookingOtp>().AsNoTracking()
            .Where(o => o.BookingId == bookingId && o.Purpose == purpose)
            .OrderByDescending(o => o.Id)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (latest is null || latest.ConsumedAt is not null)
        {
            throw BookingErrors.CodeExpired();
        }

        if (latest.InvalidatedAt is not null)
        {
            throw latest.AttemptCount >= latest.MaxAttempts ? BookingErrors.CodeLocked() : BookingErrors.CodeExpired();
        }

        if (latest.ExpiresAt <= now)
        {
            throw BookingErrors.CodeExpired();
        }

        var code = Secrets.NormaliseDigits(typedCode);
        if (CryptographicOperations.FixedTimeEquals(latest.CodeHash, Hash(bookingId, purpose, code)))
        {
            return latest;
        }

        throw await CountWrongTryAsync(latest, now, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Marks the code as used. Only one request can do this, even if two arrive together (the other gets a 409).
    /// </summary>
    public async Task ConsumeAsync(BookingOtp otp, long userId, DateTime now, Booking booking,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(otp);
        ArgumentNullException.ThrowIfNull(booking);
        var consumed = await db.Set<BookingOtp>()
            .Where(o => o.Id == otp.Id && o.ConsumedAt == null && o.InvalidatedAt == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(o => o.ConsumedAt, now)
                .SetProperty(o => o.ConsumedByUserId, userId), ct)
            .ConfigureAwait(false);
        if (consumed == 0)
        {
            throw BookingErrors.InvalidState(booking.Status, []);
        }
    }

    /// <summary>The customer's live code for this purpose, decrypted, or why there is none.</summary>
    public async Task<BookingCodeView> ShowAsync(long bookingId, BookingCodePurpose purpose, DateTime now,
        CancellationToken ct)
    {
        var latest = await db.Set<BookingOtp>().AsNoTracking()
            .Where(o => o.BookingId == bookingId && o.Purpose == purpose && o.ConsumedAt == null)
            .OrderByDescending(o => o.Id)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        var name = NameOf(purpose);
        if (latest is null)
        {
            return new BookingCodeView(name, null, "Expired", null, 0);
        }

        if (latest.InvalidatedAt is not null)
        {
            var locked = latest.AttemptCount >= latest.MaxAttempts;
            return new BookingCodeView(name, null, locked ? "Locked" : "Expired", latest.ExpiresAt, 0);
        }

        if (latest.ExpiresAt <= now)
        {
            return new BookingCodeView(name, null, "Expired", latest.ExpiresAt, 0);
        }

        return new BookingCodeView(name, Decrypt(latest.CodeEncrypted), null, latest.ExpiresAt,
            latest.MaxAttempts - latest.AttemptCount);
    }

    /// <summary>"arrival" or "completion", as used in URLs and answers.</summary>
    public static string NameOf(BookingCodePurpose purpose) =>
        purpose.ToString().ToLowerInvariant();

    private async Task<AppException> CountWrongTryAsync(BookingOtp otp, DateTime now, CancellationToken ct)
    {
        var codes = db.Set<BookingOtp>();
        await codes
            .Where(o => o.Id == otp.Id && o.ConsumedAt == null && o.InvalidatedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(o => o.AttemptCount, o => (byte)(o.AttemptCount + 1)),
                ct)
            .ConfigureAwait(false);

        var attempts = otp.AttemptCount + 1;
        if (attempts < otp.MaxAttempts)
        {
            return BookingErrors.CodeWrong(otp.MaxAttempts - attempts);
        }

        await codes
            .Where(o => o.Id == otp.Id && o.InvalidatedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(o => o.InvalidatedAt, now), ct)
            .ConfigureAwait(false);
        return BookingErrors.CodeLocked();
    }

    /// <summary>Tied to the booking and purpose, so an arrival code never works as a completion code.</summary>
    private byte[] Hash(long bookingId, BookingCodePurpose purpose, string code) =>
        HMACSHA256.HashData(Key("booking-code-check"),
            Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{bookingId}|{purpose}|{code}")));

    /// <summary>AES-GCM: nonce (12 bytes) + tag (16 bytes) + the encrypted 6 digits.</summary>
    private byte[] Encrypt(string code)
    {
        var plain = Encoding.ASCII.GetBytes(code);
        var result = new byte[NonceSize + TagSize + plain.Length];
        var nonce = result.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(Key("booking-code-display"), TagSize);
        aes.Encrypt(nonce, plain, result.AsSpan(NonceSize + TagSize), result.AsSpan(NonceSize, TagSize));
        return result;
    }

    private string Decrypt(byte[] stored)
    {
        var plain = new byte[stored.Length - NonceSize - TagSize];
        using var aes = new AesGcm(Key("booking-code-display"), TagSize);
        aes.Decrypt(stored.AsSpan(0, NonceSize), stored.AsSpan(NonceSize + TagSize), stored.AsSpan(NonceSize, TagSize),
            plain);
        return Encoding.ASCII.GetString(plain);
    }

    /// <summary>A separate 256-bit key for each use, made from the server's code secret.</summary>
    private byte[] Key(string use) =>
        HMACSHA256.HashData(Encoding.UTF8.GetBytes(options.Value.HashKey), Encoding.UTF8.GetBytes(use));
}
