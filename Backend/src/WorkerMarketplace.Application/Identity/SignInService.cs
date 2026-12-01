using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// Verify code and sign in, refresh, logout and "who am I" (FR-AUTH-001/002/004/005/006/016).
/// Access tokens last 15 minutes; refresh tokens rotate on every use, and reusing an old one ends the whole session.
/// </summary>
public sealed class SignInService(
    IAppDbContext db, IClock clock, Secrets secrets, IAccessTokenIssuer tokens,
    IOptions<AuthOptions> authOptions, ILogger<SignInService> logger)
{
    private static readonly RoleId[] ProviderRoles = [RoleId.IndividualWorker, RoleId.CompanyAdmin, RoleId.CompanyMember];

    public async Task<AuthResult> VerifyLoginCodeAsync(VerifyOtpRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!PhoneNumber.TryNormalise(request.Phone, out var phone) || request.App is not { } app || request.Code is null)
        {
            throw new AppException(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, "Please check the highlighted fields.");
        }

        // AdminWeb is for staff sign-in only.
        if (app == ClientApp.AdminWeb)
        {
            throw new AppException(ErrorKind.Forbidden, ErrorCodes.Forbidden, "Please use the staff sign-in.");
        }

        const OtpPurpose purpose = OtpPurpose.Login;
        var code = Secrets.NormaliseDigits(request.Code);
        var now = clock.UtcNow.UtcDateTime;
        var otps = db.Set<OtpRequest>();

        var otp = await otps.AsNoTracking()
            .Where(x => x.PhoneNumber == phone && x.Purpose == purpose)
            .OrderByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false)
            ?? throw IdentityErrors.NoMatchingCode();

        if (otp.ConsumedAtUtc is not null || otp.InvalidatedAtUtc is not null || otp.ExpiresAtUtc <= now)
        {
            throw IdentityErrors.CodeExpired();
        }

        if (!secrets.OtpMatches(otp.CodeHash, purpose, phone, code))
        {
            await RecordWrongAttemptAsync(otp, now, cancellationToken).ConfigureAwait(false);
        }

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async ct =>
        {
            await using var transaction = db.Database.CurrentTransaction is null
                ? await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false)
                : null;

            // Single use: only one request can consume the code.
            var consumed = await otps
                .Where(x => x.Id == otp.Id && x.ConsumedAtUtc == null && x.InvalidatedAtUtc == null && x.ExpiresAtUtc > now)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ConsumedAtUtc, now), ct).ConfigureAwait(false);
            if (consumed == 0)
            {
                throw IdentityErrors.CodeExpired();
            }

            var users = db.Set<User>();
            var user = await users.FirstOrDefaultAsync(u => u.PhoneNumber == phone && !u.IsStaff, ct).ConfigureAwait(false);
            var isNewUser = user is null;
            if (user is null)
            {
                // Every new phone account starts as a customer (FR-AUTH-016).
                user = new User { PhoneNumber = phone, PhoneVerifiedAtUtc = now, LastLoginAtUtc = now, Status = UserStatus.PendingProfile };
                users.Add(user);
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
                db.Set<UserRole>().Add(new UserRole { UserId = user.Id, RoleId = RoleId.Customer, GrantedAtUtc = now });
                db.Set<NotificationPreference>().Add(new NotificationPreference { UserId = user.Id, MarketingOptIn = false });
            }
            else
            {
                if (user.Status is UserStatus.Deactivated or UserStatus.Anonymised)
                {
                    throw IdentityErrors.Deactivated();
                }

                user.PhoneVerifiedAtUtc ??= now;
                user.LastLoginAtUtc = now;
            }

            await db.SaveChangesAsync(ct).ConfigureAwait(false);

            var roles = await ActiveRolesAsync(user.Id, ct).ConfigureAwait(false);
            var activeRole = InitialRole(app, roles);
            var session = new UserSession
            {
                UserId = user.Id, ActiveRoleId = activeRole, App = app, DeviceName = request.DeviceName,
                Platform = request.Platform, LastSeenAtUtc = now,
            };
            db.Set<UserSession>().Add(session);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);

            var (refreshToken, refreshRow) = NewRefreshToken(session, Guid.CreateVersion7(), now);
            db.Set<RefreshToken>().Add(refreshRow);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);

            if (transaction is not null)
            {
                await transaction.CommitAsync(ct).ConfigureAwait(false);
            }

            var access = tokens.Issue(new AccessTokenRequest(user.PublicId, session.PublicId, activeRole,
                user.PreferredLanguage, []));
            var bundle = new TokenBundle
            {
                AccessToken = access.Token,
                AccessTokenExpiresAtUtc = access.ExpiresAtUtc,
                RefreshToken = refreshToken,
                RefreshTokenExpiresAtUtc = refreshRow.ExpiresAtUtc,
                SessionId = session.PublicId,
                IsNewUser = isNewUser,
                RoleChoiceSuggested = app is ClientApp.CustomerWeb or ClientApp.ProviderWeb
                                      && roles.Contains(RoleId.Customer) && roles.Any(ProviderRoles.Contains),
                User = new UserSummary(user.PublicId, user.Status, IsProfileComplete(user),
                    roles.Select(r => new RoleSummary(r)).ToList(), activeRole),
            };
            return new AuthResult(bundle, refreshToken, app);
        }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<AuthResult> RefreshAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw IdentityErrors.SignInRequired();
        }

        var now = clock.UtcNow.UtcDateTime;
        var hash = Secrets.HashToken(refreshToken);
        var refreshTokens = db.Set<RefreshToken>();
        var current = await refreshTokens.AsNoTracking().FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken)
            .ConfigureAwait(false) ?? throw IdentityErrors.SignInRequired();

        if (current.UsedAtUtc is not null)
        {
            await EndFamilyAfterReuseAsync(current, now).ConfigureAwait(false);
            throw IdentityErrors.SignInRequired();
        }

        var session = await db.Set<UserSession>().FirstAsync(s => s.Id == current.SessionId, cancellationToken)
            .ConfigureAwait(false);
        var user = await db.Set<User>().AsNoTracking().FirstAsync(u => u.Id == current.UserId, cancellationToken)
            .ConfigureAwait(false);
        if (current.RevokedAtUtc is not null || current.ExpiresAtUtc <= now || session.RevokedAtUtc is not null
            || user.Status is UserStatus.Deactivated or UserStatus.Anonymised)
        {
            throw IdentityErrors.SignInRequired();
        }

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async ct =>
        {
            await using var transaction = db.Database.CurrentTransaction is null
                ? await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false)
                : null;

            // Only one request can use a refresh token; a second one is treated as reuse.
            var used = await refreshTokens
                .Where(t => t.Id == current.Id && t.UsedAtUtc == null && t.RevokedAtUtc == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAtUtc, now), ct).ConfigureAwait(false);
            if (used == 0)
            {
                throw IdentityErrors.SignInRequired();
            }

            var (newToken, newRow) = NewRefreshToken(session, current.FamilyId, now);
            refreshTokens.Add(newRow);
            session.LastSeenAtUtc = now;
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await refreshTokens.Where(t => t.Id == current.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.ReplacedByTokenId, newRow.Id), ct).ConfigureAwait(false);

            if (transaction is not null)
            {
                await transaction.CommitAsync(ct).ConfigureAwait(false);
            }

            var access = tokens.Issue(new AccessTokenRequest(user.PublicId, session.PublicId, session.ActiveRoleId,
                user.PreferredLanguage, []));
            var bundle = new TokenBundle
            {
                AccessToken = access.Token,
                AccessTokenExpiresAtUtc = access.ExpiresAtUtc,
                RefreshToken = newToken,
                RefreshTokenExpiresAtUtc = newRow.ExpiresAtUtc,
                SessionId = session.PublicId,
            };
            return new AuthResult(bundle, newToken, session.App);
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Signs out one session: the session and all its refresh tokens stop working; push to that device stops.</summary>
    public async Task LogoutAsync(Guid sessionPublicId, long userId, string reason, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow.UtcDateTime;
        var session = await db.Set<UserSession>()
            .FirstOrDefaultAsync(s => s.PublicId == sessionPublicId && s.UserId == userId, cancellationToken)
            .ConfigureAwait(false);
        if (session is null || session.RevokedAtUtc is not null)
        {
            return; // already signed out: nothing to do
        }

        session.RevokedAtUtc = now;
        session.RevokedReason = reason;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await db.Set<RefreshToken>().Where(t => t.SessionId == session.Id && t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAtUtc, now), cancellationToken).ConfigureAwait(false);
        await db.Set<DeviceToken>().Where(d => d.SessionId == session.Id && d.DisabledAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.DisabledAtUtc, now), cancellationToken).ConfigureAwait(false);
    }

    public async Task<MeResponse> GetMeAsync(long userId, Guid sessionPublicId, CancellationToken cancellationToken)
    {
        var user = await db.Set<User>().AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            .ConfigureAwait(false) ?? throw IdentityErrors.SignInRequired();
        var session = await db.Set<UserSession>().AsNoTracking()
            .FirstOrDefaultAsync(s => s.PublicId == sessionPublicId && s.UserId == userId, cancellationToken)
            .ConfigureAwait(false) ?? throw IdentityErrors.SignInRequired();
        var roles = await ActiveRolesAsync(userId, cancellationToken).ConfigureAwait(false);
        var ageConfirmed = await db.Set<TermsAcceptance>().AsNoTracking()
            .AnyAsync(t => t.UserId == userId && t.AgeConfirmed18, cancellationToken).ConfigureAwait(false);

        return new MeResponse(
            user.PublicId, user.PhoneNumber, user.FullName, user.PreferredLanguage, user.Status, user.IsStaff,
            IsProfileComplete(user),
            new TermsStatus(AcceptanceRequired: !ageConfirmed, AgeConfirmed18: ageConfirmed),
            Restriction: null,
            roles.Select(r => new RoleSummary(r)).ToList(), session.ActiveRoleId,
            Outstanding: [], DeletionBlockers: [], CanRequestDeletion: false,
            Permissions: [], user.MustChangePassword);
    }

    private async Task RecordWrongAttemptAsync(OtpRequest otp, DateTime now, CancellationToken ct)
    {
        var otps = db.Set<OtpRequest>();
        await otps.Where(x => x.Id == otp.Id && x.ConsumedAtUtc == null && x.InvalidatedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AttemptCount, x => (byte)(x.AttemptCount + 1)), ct)
            .ConfigureAwait(false);

        var attempts = otp.AttemptCount + 1;
        if (attempts >= otp.MaxAttempts)
        {
            await otps.Where(x => x.Id == otp.Id && x.InvalidatedAtUtc == null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.InvalidatedAtUtc, now), ct).ConfigureAwait(false);
            throw IdentityErrors.TooManyAttempts();
        }

        throw IdentityErrors.WrongCode(otp.MaxAttempts - attempts);
    }

    private async Task EndFamilyAfterReuseAsync(RefreshToken reused, DateTime now)
    {
        // Reuse of an already-rotated token means it may have been stolen: end the whole session (FR-AUTH-004).
        logger.LogWarning("Refresh token reuse detected; session {SessionId} ended", reused.SessionId);
        await db.Set<RefreshToken>().Where(t => t.FamilyId == reused.FamilyId && t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAtUtc, now), CancellationToken.None).ConfigureAwait(false);
        await db.Set<UserSession>().Where(s => s.Id == reused.SessionId && s.RevokedAtUtc == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.RevokedAtUtc, now)
                .SetProperty(x => x.RevokedReason, "TokenReuse"), CancellationToken.None).ConfigureAwait(false);
    }

    private async Task<List<RoleId>> ActiveRolesAsync(long userId, CancellationToken ct)
    {
        var stored = await db.Set<UserRole>().AsNoTracking()
            .Where(r => r.UserId == userId && r.RevokedAtUtc == null)
            .Select(r => r.RoleId).ToListAsync(ct).ConfigureAwait(false);
        // Include roles added in this unit of work but not yet saved.
        var pending = db.Set<UserRole>().Local.Where(r => r.UserId == userId && r.RevokedAtUtc == null).Select(r => r.RoleId);
        return stored.Concat(pending).Distinct().Order().ToList();
    }

    /// <summary>Customer apps start as Customer; provider apps start in the provider role if the user has one (D-019).</summary>
    internal static RoleId InitialRole(ClientApp app, IReadOnlyCollection<RoleId> roles) => app switch
    {
        ClientApp.ProviderApp or ClientApp.ProviderWeb => ProviderRoles.FirstOrDefault(roles.Contains, RoleId.Customer),
        _ => RoleId.Customer,
    };

    private static bool IsProfileComplete(User user) => user.Status != UserStatus.PendingProfile && user.FullName is not null;

    private (string Token, RefreshToken Row) NewRefreshToken(UserSession session, Guid familyId, DateTime now)
    {
        var token = Secrets.NewRefreshToken();
        var row = new RefreshToken
        {
            SessionId = session.Id,
            UserId = session.UserId,
            TokenHash = Secrets.HashToken(token),
            FamilyId = familyId,
            ExpiresAtUtc = now.AddDays(authOptions.Value.RefreshTokenDays),
        };
        return (token, row);
    }
}
