using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// Verify code and sign in (phone and staff), refresh, logout and "who am I" (FR-AUTH-001/002/004/005/006/014/016).
/// Access tokens last 15 minutes; refresh tokens rotate on every use, and reusing an old one ends the whole session.
/// Staff sessions end 12 hours after sign-in, however often they refresh.
/// </summary>
public sealed class SignInService(
    IAppDbContext db, IClock clock, Secrets secrets, IAccessTokenIssuer tokens, AuditTrail audit, IProviderAccess providers,
    IOptions<AuthOptions> authOptions, IOptions<StaffOptions> staffOptions, ILogger<SignInService> logger)
{
    private static readonly RoleId[] ProviderRoles = [RoleId.IndividualWorker, RoleId.CompanyAdmin, RoleId.CompanyMember];
    private static readonly RoleId[] StaffRoles = [RoleId.Admin, RoleId.SupportAgent];

    /// <summary>POST /auth/verify-otp: phone sign-in (<c>Login</c>) or staff step 2 (<c>StaffLogin</c>).</summary>
    public Task<AuthResult> VerifyLoginCodeAsync(VerifyOtpRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.App is not { } app || request.Code is null)
        {
            throw new AppException(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, "Please check the highlighted fields.");
        }

        // The admin website is for staff only, and staff sign in only there.
        var isStaffPurpose = request.Purpose == OtpPurpose.StaffLogin;
        if (isStaffPurpose != (app == ClientApp.AdminWeb))
        {
            throw new AppException(ErrorKind.Forbidden, ErrorCodes.Forbidden,
                isStaffPurpose ? "Staff sign in on the admin website." : "Please use the staff sign-in.");
        }

        return isStaffPurpose
            ? VerifyStaffCodeAsync(request, Secrets.NormaliseDigits(request.Code), cancellationToken)
            : VerifyPhoneCodeAsync(request, app, Secrets.NormaliseDigits(request.Code), cancellationToken);
    }

    private async Task<AuthResult> VerifyPhoneCodeAsync(VerifyOtpRequest request, ClientApp app, string code,
        CancellationToken cancellationToken)
    {
        if (!PhoneNumber.TryNormalise(request.Phone, out var phone))
        {
            throw new AppException(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, "Please check the highlighted fields.");
        }

        var now = clock.UtcNow.UtcDateTime;
        var otp = await LatestCodeAsync(phone, OtpPurpose.Login, null, cancellationToken).ConfigureAwait(false);
        await CheckCodeAsync(otp, OtpPurpose.Login, phone, code, now, cancellationToken).ConfigureAwait(false);

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async ct =>
        {
            await using var transaction = await BeginAsync(ct).ConfigureAwait(false);
            await ConsumeAsync(otp, now, ct).ConfigureAwait(false);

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
            var (session, refreshToken, refreshRow) = await OpenSessionAsync(user, activeRole, app, request,
                now.AddDays(authOptions.Value.RefreshTokenDays), now, ct).ConfigureAwait(false);

            if (transaction is not null)
            {
                await transaction.CommitAsync(ct).ConfigureAwait(false);
            }

            var bundle = Bundle(user, session, activeRole, [], refreshToken, refreshRow) with
            {
                IsNewUser = isNewUser,
                RoleChoiceSuggested = app is ClientApp.CustomerWeb or ClientApp.ProviderWeb
                                      && roles.Contains(RoleId.Customer) && roles.Any(ProviderRoles.Contains),
                User = new UserSummary(user.PublicId, user.Status, IsProfileComplete(user),
                    roles.Select(r => new RoleSummary(r)).ToList(), activeRole),
            };
            return new AuthResult(bundle, refreshToken, app);
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Staff step 2: the code sent to the staff member's phone after the password check (FR-AUTH-014).</summary>
    private async Task<AuthResult> VerifyStaffCodeAsync(VerifyOtpRequest request, string code, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow.UtcDateTime;
        var userId = secrets.ReadChallenge(request.ChallengeId, now) ?? throw IdentityErrors.ChallengeInvalid();
        var user = await db.Set<User>().FirstOrDefaultAsync(u => u.Id == userId && u.IsStaff, cancellationToken)
            .ConfigureAwait(false);
        if (user is null || user.Status != UserStatus.Active || user.PhoneNumber is null || user.MustChangePassword)
        {
            throw IdentityErrors.ChallengeInvalid();
        }

        var entityId = user.PublicId.ToString();
        var otp = await LatestCodeAsync(user.PhoneNumber, OtpPurpose.StaffLogin, user.Id, cancellationToken).ConfigureAwait(false);
        try
        {
            await CheckCodeAsync(otp, OtpPurpose.StaffLogin, user.PhoneNumber, code, now, cancellationToken).ConfigureAwait(false);
        }
        catch (AppException ex)
        {
            await audit.RecordNowAsync("auth.staff-login", "User", entityId, user.Id, "Staff",
                new { result = "Failure", reason = ex.Code }, CancellationToken.None).ConfigureAwait(false);
            throw;
        }

        var roles = await ActiveRolesAsync(user.Id, cancellationToken).ConfigureAwait(false);
        var staffRole = StaffRoles.FirstOrDefault(roles.Contains);
        if (staffRole == default)
        {
            throw new AppException(ErrorKind.Forbidden, ErrorCodes.Forbidden, "This account has no staff role.");
        }

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async ct =>
        {
            await using var transaction = await BeginAsync(ct).ConfigureAwait(false);
            await ConsumeAsync(otp, now, ct).ConfigureAwait(false);

            user.LastLoginAtUtc = now;
            var permissions = await PermissionsAsync(user.Id, ct).ConfigureAwait(false);
            var (session, refreshToken, refreshRow) = await OpenSessionAsync(user, staffRole, ClientApp.AdminWeb, request,
                now.AddHours(staffOptions.Value.SessionHours), now, ct).ConfigureAwait(false);
            audit.Add("auth.staff-login", "User", entityId, user.Id, staffRole.ToString(),
                new { result = "Success", session = session.PublicId });
            await db.SaveChangesAsync(ct).ConfigureAwait(false);

            if (transaction is not null)
            {
                await transaction.CommitAsync(ct).ConfigureAwait(false);
            }

            var bundle = Bundle(user, session, staffRole, permissions, refreshToken, refreshRow) with
            {
                IsNewUser = false,
                RoleChoiceSuggested = false,
                User = new UserSummary(user.PublicId, user.Status, IsProfileComplete(user),
                    roles.Select(r => new RoleSummary(r)).ToList(), staffRole),
            };
            return new AuthResult(bundle, refreshToken, ClientApp.AdminWeb);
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

        // Customers/providers: 30 more days from now. Staff: the session's original end time stays (no extension).
        var expires = user.IsStaff ? current.ExpiresAtUtc : now.AddDays(authOptions.Value.RefreshTokenDays);
        // Permissions are read again, so a change applies at the next refresh.
        var permissions = user.IsStaff ? await PermissionsAsync(user.Id, cancellationToken).ConfigureAwait(false) : [];

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async ct =>
        {
            await using var transaction = await BeginAsync(ct).ConfigureAwait(false);

            // Only one request can use a refresh token; a second one is treated as reuse.
            var used = await refreshTokens
                .Where(t => t.Id == current.Id && t.UsedAtUtc == null && t.RevokedAtUtc == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAtUtc, now), ct).ConfigureAwait(false);
            if (used == 0)
            {
                throw IdentityErrors.SignInRequired();
            }

            var (newToken, newRow) = NewRefreshToken(session, current.FamilyId, expires);
            refreshTokens.Add(newRow);
            session.LastSeenAtUtc = now;
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await refreshTokens.Where(t => t.Id == current.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.ReplacedByTokenId, newRow.Id), ct).ConfigureAwait(false);

            if (transaction is not null)
            {
                await transaction.CommitAsync(ct).ConfigureAwait(false);
            }

            return new AuthResult(Bundle(user, session, session.ActiveRoleId, permissions, newToken, newRow), newToken, session.App);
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

    /// <summary>
    /// PUT /auth/me/active-role (FR-AUTH-006, D-016, D-019): same session, new tokens, refresh token rotated in the same
    /// family. The role must be held, usable and allowed in this app (customer app ↔ provider roles is a hand-off).
    /// </summary>
    public async Task<AuthResult> SwitchActiveRoleAsync(long userId, Guid sessionPublicId, RoleId role,
        CancellationToken cancellationToken)
    {
        var now = clock.UtcNow.UtcDateTime;
        var session = await db.Set<UserSession>()
            .FirstOrDefaultAsync(s => s.PublicId == sessionPublicId && s.UserId == userId && s.RevokedAtUtc == null, cancellationToken)
            .ConfigureAwait(false) ?? throw IdentityErrors.SignInRequired();
        var user = await db.Set<User>().AsNoTracking().FirstAsync(u => u.Id == userId, cancellationToken).ConfigureAwait(false);
        var roles = await ActiveRolesAsync(userId, cancellationToken).ConfigureAwait(false);

        var allowedInApp = session.App switch
        {
            ClientApp.CustomerApp => role == RoleId.Customer,
            ClientApp.ProviderApp => ProviderRoles.Contains(role),
            ClientApp.CustomerWeb or ClientApp.ProviderWeb => role == RoleId.Customer || ProviderRoles.Contains(role),
            _ => false, // staff sessions don't switch roles
        };
        var usable = roles.Contains(role) && !StaffRoles.Contains(role)
                     && (role != RoleId.CompanyMember
                         || await providers.HasActiveMembershipAsync(userId, cancellationToken).ConfigureAwait(false));
        if (!allowedInApp || !usable)
        {
            throw new AppException(ErrorKind.Forbidden, ErrorCodes.Forbidden, "This role is no longer available.");
        }

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async ct =>
        {
            await using var transaction = await BeginAsync(ct).ConfigureAwait(false);
            var refreshTokens = db.Set<RefreshToken>();
            var current = await refreshTokens.AsNoTracking()
                .Where(t => t.SessionId == session.Id && t.UsedAtUtc == null && t.RevokedAtUtc == null && t.ExpiresAtUtc > now)
                .OrderByDescending(t => t.Id).FirstOrDefaultAsync(ct).ConfigureAwait(false)
                ?? throw IdentityErrors.SignInRequired();
            var used = await refreshTokens.Where(t => t.Id == current.Id && t.UsedAtUtc == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAtUtc, now), ct).ConfigureAwait(false);
            if (used == 0)
            {
                throw IdentityErrors.SignInRequired();
            }

            session.ActiveRoleId = role;
            session.LastSeenAtUtc = now;
            var (newToken, newRow) = NewRefreshToken(session, current.FamilyId, now.AddDays(authOptions.Value.RefreshTokenDays));
            refreshTokens.Add(newRow);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await refreshTokens.Where(t => t.Id == current.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.ReplacedByTokenId, newRow.Id), ct).ConfigureAwait(false);

            if (transaction is not null)
            {
                await transaction.CommitAsync(ct).ConfigureAwait(false);
            }

            var bundle = Bundle(user, session, role, [], newToken, newRow) with { ActiveRole = role };
            return new AuthResult(bundle, newToken, session.App);
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>GET /auth/sessions: my sessions that are still signed in.</summary>
    public async Task<SessionList> ListSessionsAsync(long userId, Guid currentSessionPublicId, CancellationToken cancellationToken)
    {
        var sessions = await db.Set<UserSession>().AsNoTracking()
            .Where(s => s.UserId == userId && s.RevokedAtUtc == null)
            .OrderByDescending(s => s.LastSeenAtUtc)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return new SessionList(sessions.Select(s => new SessionItem(s.PublicId, s.App, s.DeviceName, s.Platform,
            s.ActiveRoleId, s.CreatedAtUtc, s.LastSeenAtUtc, s.PublicId == currentSessionPublicId)).ToList());
    }

    /// <summary>POST /auth/sessions/{id}/revoke: sign out one of my devices. Another user's session → 404.</summary>
    public async Task RevokeSessionAsync(long userId, Guid sessionPublicId, CancellationToken cancellationToken)
    {
        var exists = await db.Set<UserSession>().AnyAsync(s => s.PublicId == sessionPublicId && s.UserId == userId, cancellationToken)
            .ConfigureAwait(false);
        if (!exists)
        {
            throw AppException.NotFound();
        }

        await LogoutAsync(sessionPublicId, userId, "UserRevoked", cancellationToken).ConfigureAwait(false);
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
        var permissions = user.IsStaff ? await PermissionsAsync(userId, cancellationToken).ConfigureAwait(false) : [];

        return new MeResponse(
            user.PublicId, user.PhoneNumber, user.FullName, user.PreferredLanguage, user.Status, user.IsStaff,
            IsProfileComplete(user),
            new TermsStatus(AcceptanceRequired: !user.IsStaff && !ageConfirmed, AgeConfirmed18: ageConfirmed),
            Restriction: null,
            roles.Select(r => new RoleSummary(r)).ToList(), session.ActiveRoleId,
            Outstanding: [], DeletionBlockers: [], CanRequestDeletion: false,
            permissions, user.MustChangePassword);
    }

    // ---------- shared steps ----------

    private Task<OtpRequest?> LatestCodeAsync(string phone, OtpPurpose purpose, long? userId, CancellationToken ct) =>
        db.Set<OtpRequest>().AsNoTracking()
            .Where(x => x.PhoneNumber == phone && x.Purpose == purpose && (userId == null || x.UserId == userId))
            .OrderByDescending(x => x.Id)
            .FirstOrDefaultAsync(ct);

    /// <summary>Expired / used / cancelled → OTP_EXPIRED; wrong → counts an attempt (locks after 5).</summary>
    private async Task CheckCodeAsync(OtpRequest? otp, OtpPurpose purpose, string phone, string code, DateTime now,
        CancellationToken ct)
    {
        if (otp is null)
        {
            throw IdentityErrors.NoMatchingCode();
        }

        if (otp.ConsumedAtUtc is not null || otp.InvalidatedAtUtc is not null || otp.ExpiresAtUtc <= now)
        {
            throw IdentityErrors.CodeExpired();
        }

        if (!secrets.OtpMatches(otp.CodeHash, purpose, phone, code))
        {
            await RecordWrongAttemptAsync(otp, now, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Single use: only one request can consume the code.</summary>
    private async Task ConsumeAsync(OtpRequest? otp, DateTime now, CancellationToken ct)
    {
        var consumed = await db.Set<OtpRequest>()
            .Where(x => x.Id == otp!.Id && x.ConsumedAtUtc == null && x.InvalidatedAtUtc == null && x.ExpiresAtUtc > now)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ConsumedAtUtc, now), ct).ConfigureAwait(false);
        if (consumed == 0)
        {
            throw IdentityErrors.CodeExpired();
        }
    }

    private async Task<(UserSession Session, string RefreshToken, RefreshToken Row)> OpenSessionAsync(User user,
        RoleId activeRole, ClientApp app, VerifyOtpRequest request, DateTime refreshExpires, DateTime now, CancellationToken ct)
    {
        var session = new UserSession
        {
            UserId = user.Id, ActiveRoleId = activeRole, App = app, DeviceName = request.DeviceName,
            Platform = request.Platform, LastSeenAtUtc = now,
        };
        db.Set<UserSession>().Add(session);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        var (refreshToken, refreshRow) = NewRefreshToken(session, Guid.CreateVersion7(), refreshExpires);
        db.Set<RefreshToken>().Add(refreshRow);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return (session, refreshToken, refreshRow);
    }

    private TokenBundle Bundle(User user, UserSession session, RoleId activeRole, IReadOnlyList<string> permissions,
        string refreshToken, RefreshToken refreshRow)
    {
        var access = tokens.Issue(new AccessTokenRequest(user.PublicId, session.PublicId, activeRole,
            user.PreferredLanguage, permissions));
        return new TokenBundle
        {
            AccessToken = access.Token,
            AccessTokenExpiresAtUtc = access.ExpiresAtUtc,
            RefreshToken = refreshToken,
            RefreshTokenExpiresAtUtc = refreshRow.ExpiresAtUtc,
            SessionId = session.PublicId,
        };
    }

    /// <summary>Starts a transaction unless the caller already has one (tests run everything in one).</summary>
    private async Task<IDbContextTransaction?> BeginAsync(CancellationToken ct) =>
        db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false) : null;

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

    /// <summary>Current (not revoked) staff permission codes.</summary>
    private Task<List<string>> PermissionsAsync(long userId, CancellationToken ct) =>
        (from sp in db.Set<StaffPermission>()
         join p in db.Set<Permission>() on sp.PermissionId equals p.Id
         where sp.UserId == userId && sp.RevokedAtUtc == null
         orderby p.Code
         select p.Code).ToListAsync(ct);

    /// <summary>Customer apps start as Customer; provider apps start in the provider role if the user has one (D-019).</summary>
    internal static RoleId InitialRole(ClientApp app, IReadOnlyCollection<RoleId> roles) => app switch
    {
        ClientApp.ProviderApp or ClientApp.ProviderWeb => ProviderRoles.FirstOrDefault(roles.Contains, RoleId.Customer),
        _ => RoleId.Customer,
    };

    private static bool IsProfileComplete(User user) => user.Status != UserStatus.PendingProfile && user.FullName is not null;

    private static (string Token, RefreshToken Row) NewRefreshToken(UserSession session, Guid familyId, DateTime expiresAtUtc)
    {
        var token = Secrets.NewRefreshToken();
        var row = new RefreshToken
        {
            SessionId = session.Id,
            UserId = session.UserId,
            TokenHash = Secrets.HashToken(token),
            FamilyId = familyId,
            // Stored with millisecond precision (datetime2(3)); round now so every response shows the same value.
            ExpiresAtUtc = new DateTime(expiresAtUtc.Ticks - (expiresAtUtc.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc),
        };
        return (token, row);
    }
}
