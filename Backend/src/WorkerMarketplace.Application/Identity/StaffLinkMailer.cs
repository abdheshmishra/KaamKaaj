using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// Issues a staff set-up or reset link (T-02) and queues the email that carries it (D-114). Only the token's hash is
/// stored with the link; the email row is wiped once sent. Earlier unused links of the same person stop working.
/// Joins the caller's save.
/// </summary>
public sealed class StaffLinkMailer(IAppDbContext db, IEmailSender email, IOptions<StaffOptions> options)
{
    public const string MessageType = "email.staff-password-link";

    /// <summary>Refuses early (503) when no email service is set up, before anything is changed.</summary>
    public void EnsureCanSend()
    {
        if (!email.IsConfigured)
        {
            throw new AppException(ErrorKind.ServiceUnavailable, ErrorCodes.ServiceUnavailable,
                "No email service is set up yet, so the link can't be sent.");
        }
    }

    public async Task<DateTime> IssueAsync(User staff, StaffPasswordLinkPurpose purpose, long issuedByUserId,
        DateTime now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(staff);
        EnsureCanSend();
        await db.Set<StaffPasswordLink>()
            .Where(l => l.UserId == staff.Id && l.UsedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(l => l.UsedAt, now), ct)
            .ConfigureAwait(false);

        var token = Secrets.NewPasswordLinkToken();
        var settings = options.Value;
        var expires = now.AddHours(settings.PasswordLinkHours);
        db.Set<StaffPasswordLink>().Add(new StaffPasswordLink
        {
            UserId = staff.Id,
            Purpose = purpose,
            TokenHash = Secrets.HashToken(token),
            ExpiresAt = expires,
            IssuedByUserId = issuedByUserId,
        });

        var url = $"{settings.AdminSiteUrl.TrimEnd('/')}/password/{token}";
        var setUp = purpose == StaffPasswordLinkPurpose.SetUp;
        var subject = setUp ? "Set up your Worker Marketplace staff account" : "Reset your Worker Marketplace password";
        var body = $"""
            Hello {staff.FullName},

            {(setUp ? "A staff account was made for you." : "An admin asked for a new password for your account.")}
            Open this link to choose your password. It works once and ends at {expires:yyyy-MM-dd HH:mm} UTC:
            {url}

            If you did not expect this email, tell your admin.
            """;
        db.Set<OutboxMessage>().Add(new OutboxMessage
        {
            MessageType = MessageType,
            Channel = OutboxChannel.Email,
            PayloadJson = JsonSerializer.Serialize(new { to = staff.Email, subject, body }),
            IdempotencyKey = $"{MessageType}:{Guid.NewGuid():N}",
            NextAttemptAt = now,
        });
        return expires;
    }
}
