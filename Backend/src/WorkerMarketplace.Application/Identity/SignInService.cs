using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Customers;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// Checks a one-time code and signs the person in: customers and providers by phone (a new number gets a new
/// customer account), staff after their password step. Staff sessions end a fixed time after sign-in.
/// </summary>
public sealed class SignInService(
    IAppDbContext db,
    IClock clock,
    Secrets secrets,
    OtpVerifier otpVerifier,
    SessionTokenFactory sessionTokens,
    AuditTrail audit,
    IOptions<AuthOptions> authOptions,
    IOptions<StaffOptions> staffOptions)
{
    private const string StaffLoginAction = "auth.staff-login";

    /// <summary>POST /auth/verify-otp: phone sign-in (<c>Login</c>) or staff step 2 (<c>StaffLogin</c>).</summary>
    public Task<AuthResult> VerifyLoginCodeAsync(VerifyOtpRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.App is not { } app || request.Code is null)
        {
            throw FieldsInvalid();
        }

        // The admin website is for staff only, and staff sign in only there.
        var isStaffPurpose = request.Purpose == OtpPurpose.StaffLogin;
        if (isStaffPurpose != (app == ClientApp.AdminWeb))
        {
            var message = isStaffPurpose ? "Staff sign in on the admin website." : "Please use the staff sign-in.";
            throw new AppException(ErrorKind.Forbidden, ErrorCodes.Forbidden, message);
        }

        var code = Secrets.NormaliseDigits(request.Code);
        return isStaffPurpose
            ? VerifyStaffCodeAsync(request, code, cancellationToken)
            : VerifyPhoneCodeAsync(request, app, code, cancellationToken);
    }

    /// <summary>
    /// Customer apps start as Customer; provider apps start in the provider role if the user has one.
    /// </summary>
    internal static RoleId InitialRole(ClientApp app, IReadOnlyCollection<RoleId> roles) => app switch
    {
        ClientApp.ProviderApp or ClientApp.ProviderWeb =>
            AccountRules.ProviderRoles.FirstOrDefault(roles.Contains, RoleId.Customer),
        _ => RoleId.Customer,
    };

    private async Task<AuthResult> VerifyPhoneCodeAsync(VerifyOtpRequest request, ClientApp app, string code,
        CancellationToken cancellationToken)
    {
        if (!PhoneNumber.TryNormalise(request.Phone, out var phone))
        {
            throw FieldsInvalid();
        }

        var now = clock.UtcNow.UtcDateTime;
        var latest = await otpVerifier.FindLatestAsync(phone, OtpPurpose.Login, null, cancellationToken)
            .ConfigureAwait(false);
        var otp = await otpVerifier.CheckAsync(latest, OtpPurpose.Login, phone, code, now, cancellationToken)
            .ConfigureAwait(false);

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async ct =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(ct).ConfigureAwait(false);
            await otpVerifier.ConsumeAsync(otp, now, ct).ConfigureAwait(false);

            var (user, isNewUser) = await FindOrCreatePhoneUserAsync(phone, now, ct).ConfigureAwait(false);
            var roles = await db.ActiveRolesAsync(user.Id, ct).ConfigureAwait(false);
            var activeRole = InitialRole(app, roles);
            var refreshExpires = now.AddDays(authOptions.Value.RefreshTokenDays);
            var (session, refreshToken, refreshRow) = await OpenSessionAsync(user, activeRole, app, request,
                refreshExpires, now, ct).ConfigureAwait(false);

            await transaction.CommitIfStartedAsync(ct).ConfigureAwait(false);

            var bundle = sessionTokens.CreateBundle(user, session, activeRole, [], refreshToken, refreshRow) with
            {
                IsNewUser = isNewUser,
                RoleChoiceSuggested = SuggestsRoleChoice(app, roles),
                User = SummaryOf(user, roles, activeRole),
            };
            return new AuthResult(bundle, refreshToken, app);
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Staff step 2: the code sent to the staff member's phone after the password check.</summary>
    private async Task<AuthResult> VerifyStaffCodeAsync(VerifyOtpRequest request, string code,
        CancellationToken cancellationToken)
    {
        var now = clock.UtcNow.UtcDateTime;
        var user = await FindChallengedStaffAsync(request.ChallengeId, now, cancellationToken).ConfigureAwait(false);
        var otp = await CheckStaffCodeAsync(user, code, now, cancellationToken).ConfigureAwait(false);

        var roles = await db.ActiveRolesAsync(user.Id, cancellationToken).ConfigureAwait(false);
        var staffRole = AccountRules.StaffRoles.FirstOrDefault(roles.Contains);
        if (staffRole == default)
        {
            throw new AppException(ErrorKind.Forbidden, ErrorCodes.Forbidden, "This account has no staff role.");
        }

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async ct =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(ct).ConfigureAwait(false);
            await otpVerifier.ConsumeAsync(otp, now, ct).ConfigureAwait(false);

            user.LastLoginAt = now;
            var permissions = await db.StaffPermissionCodesAsync(user.Id, ct).ConfigureAwait(false);
            var sessionEnds = now.AddHours(staffOptions.Value.SessionHours);
            var (session, refreshToken, refreshRow) = await OpenSessionAsync(user, staffRole, ClientApp.AdminWeb,
                request, sessionEnds, now, ct).ConfigureAwait(false);
            audit.Add(StaffLoginAction, "User", user.PublicId.ToString(), user.Id, staffRole.ToString(),
                new { result = "Success", session = session.PublicId });
            await db.SaveChangesAsync(ct).ConfigureAwait(false);

            await transaction.CommitIfStartedAsync(ct).ConfigureAwait(false);

            var tokens = sessionTokens.CreateBundle(user, session, staffRole, permissions, refreshToken, refreshRow);
            var bundle = tokens with
            {
                IsNewUser = false,
                RoleChoiceSuggested = false,
                User = SummaryOf(user, roles, staffRole),
            };
            return new AuthResult(bundle, refreshToken, ClientApp.AdminWeb);
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Finds the account for this phone, or creates a new customer account for a new number.</summary>
    private async Task<(User User, bool IsNew)> FindOrCreatePhoneUserAsync(string phone, DateTime now,
        CancellationToken ct)
    {
        var user = await db.Set<User>()
            .FirstOrDefaultAsync(u => u.PhoneNumber == phone && !u.IsStaff, ct)
            .ConfigureAwait(false);
        if (user is null)
        {
            var created = await CreateCustomerAsync(phone, now, ct).ConfigureAwait(false);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return (created, true);
        }

        if (user.Status is UserStatus.Deactivated or UserStatus.Anonymised)
        {
            throw IdentityErrors.Deactivated();
        }

        user.PhoneVerifiedAt ??= now;
        user.LastLoginAt = now;
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return (user, false);
    }

    /// <summary>
    /// Every new phone account starts as a customer (with an empty customer profile) and with marketing messages
    /// switched off.
    /// </summary>
    private async Task<User> CreateCustomerAsync(string phone, DateTime now, CancellationToken ct)
    {
        var user = new User
        {
            PhoneNumber = phone,
            PhoneVerifiedAt = now,
            LastLoginAt = now,
            Status = UserStatus.PendingProfile,
        };
        db.Set<User>().Add(user);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        db.Set<UserRole>().Add(new UserRole { UserId = user.Id, RoleId = RoleId.Customer, GrantedAt = now });
        db.Set<CustomerProfile>().Add(new CustomerProfile { UserId = user.Id });
        db.Set<NotificationPreference>().Add(new NotificationPreference { UserId = user.Id, MarketingOptIn = false });
        return user;
    }

    /// <summary>The staff member behind a step-1 challenge, if they may still sign in.</summary>
    private async Task<User> FindChallengedStaffAsync(string? challengeId, DateTime now, CancellationToken ct)
    {
        var userId = secrets.ReadChallenge(challengeId, now) ?? throw IdentityErrors.ChallengeInvalid();
        var user = await db.Set<User>()
            .FirstOrDefaultAsync(u => u.Id == userId && u.IsStaff, ct)
            .ConfigureAwait(false);
        if (user is null || user.Status != UserStatus.Active || user.PhoneNumber is null || user.MustChangePassword)
        {
            throw IdentityErrors.ChallengeInvalid();
        }

        return user;
    }

    /// <summary>Checks the staff code; every failed attempt is written to the audit log.</summary>
    private async Task<OtpRequest> CheckStaffCodeAsync(User user, string code, DateTime now, CancellationToken ct)
    {
        var phone = user.PhoneNumber!;
        var latest = await otpVerifier.FindLatestAsync(phone, OtpPurpose.StaffLogin, user.Id, ct).ConfigureAwait(false);
        try
        {
            return await otpVerifier.CheckAsync(latest, OtpPurpose.StaffLogin, phone, code, now, ct)
                .ConfigureAwait(false);
        }
        catch (AppException ex)
        {
            await audit.RecordNowAsync(StaffLoginAction, "User", user.PublicId.ToString(), user.Id, "Staff",
                new { result = "Failure", reason = ex.Code }, CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private async Task<(UserSession Session, string RefreshToken, RefreshToken Row)> OpenSessionAsync(User user,
        RoleId activeRole, ClientApp app, VerifyOtpRequest request, DateTime refreshExpires, DateTime now,
        CancellationToken ct)
    {
        var session = new UserSession
        {
            UserId = user.Id,
            ActiveRoleId = activeRole,
            App = app,
            DeviceName = request.DeviceName,
            Platform = request.Platform,
            LastSeenAt = now,
        };
        db.Set<UserSession>().Add(session);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        var (refreshToken, refreshRow) = SessionTokenFactory.NewRefreshToken(session, Guid.CreateVersion7(),
            refreshExpires);
        db.Set<RefreshToken>().Add(refreshRow);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return (session, refreshToken, refreshRow);
    }

    /// <summary>On the websites, someone with both customer and provider roles is offered the choice.</summary>
    private static bool SuggestsRoleChoice(ClientApp app, List<RoleId> roles) =>
        app is ClientApp.CustomerWeb or ClientApp.ProviderWeb
        && roles.Contains(RoleId.Customer)
        && roles.Any(AccountRules.ProviderRoles.Contains);

    private static UserSummary SummaryOf(User user, List<RoleId> roles, RoleId activeRole) =>
        new(user.PublicId, user.Status, AccountRules.IsProfileComplete(user),
            roles.Select(role => new RoleSummary(role)).ToList(), activeRole);

    private static AppException FieldsInvalid() =>
        new(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, "Please check the highlighted fields.");
}
