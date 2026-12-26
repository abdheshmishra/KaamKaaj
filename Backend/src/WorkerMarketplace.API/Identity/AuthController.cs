using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.API.Identity;

/// <summary>Phone sign-in for customers and providers, staff sign-in, and managing signed-in sessions.</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/auth")]
[Produces("application/json")]
public sealed class AuthController(
    OtpSender otpSender,
    SignInService signIn,
    SessionService sessions,
    AccountSummaryService accountSummary) : ControllerBase
{
    internal const string RefreshCookieName = "rt";
    internal const string RefreshCookiePath = "/api/v1/auth";

    /// <summary>Send a one-time code on WhatsApp (or by SMS, when set so). Same answer whether or not the number has an account.</summary>
    [HttpPost("send-otp")]
    [AllowAnonymous]
    [ProducesResponseType<SendOtpResponse>(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> SendOtp(SendOtpRequest request,
        [FromServices] IValidator<SendOtpRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var result = request.Purpose == OtpPurpose.StaffLogin
            ? await otpSender.ResendStaffCodeAsync(request, ClientIp(), ct).ConfigureAwait(false)
            : await otpSender.SendLoginCodeAsync(request, ClientIp(), ct).ConfigureAwait(false);
        return Accepted(result);
    }

    /// <summary>Staff step 1: work email + password. Sends a code to the staff member's phone.</summary>
    [HttpPost("staff/login")]
    [AllowAnonymous]
    [ProducesResponseType<StaffChallengeResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StaffChallengeResponse>> StaffLogin(StaffLoginRequest request,
        [FromServices] IValidator<StaffLoginRequest> validator, [FromServices] StaffSignInService staffSignIn,
        CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await staffSignIn.CheckPasswordAsync(request, ClientIp(), ct).ConfigureAwait(false));
    }

    /// <summary>Check a staff set-up / reset link before showing the "choose a password" form.</summary>
    [HttpGet("staff/password-links/{token}")]
    [AllowAnonymous]
    [ProducesResponseType<PasswordLinkInfo>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PasswordLinkInfo>> CheckPasswordLink(string token,
        [FromServices] StaffPasswordLinkService passwordLinks, CancellationToken ct) =>
        Ok(await passwordLinks.CheckLinkAsync(token, ct).ConfigureAwait(false));

    /// <summary>Set a staff password from a link. Does not sign in; ends the staff member's other sessions.</summary>
    [HttpPost("staff/password")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetStaffPassword(SetStaffPasswordRequest request,
        [FromServices] IValidator<SetStaffPasswordRequest> validator,
        [FromServices] StaffPasswordLinkService passwordLinks, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        await passwordLinks.SetPasswordAsync(request, ct).ConfigureAwait(false);
        return NoContent();
    }

    /// <summary>Check the code and sign in (creates the account for a new number).</summary>
    [HttpPost("verify-otp")]
    [AllowAnonymous]
    [ProducesResponseType<TokenBundle>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TokenBundle>> VerifyOtp(VerifyOtpRequest request,
        [FromServices] IValidator<VerifyOtpRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var result = await signIn.VerifyLoginCodeAsync(request, ct).ConfigureAwait(false);
        return Ok(Deliver(result));
    }

    /// <summary>
    /// Swap a refresh token for new tokens. Mobile sends it in the body; web uses the HttpOnly cookie.
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType<TokenBundle>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TokenBundle>> Refresh(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RefreshRequest? request,
        [FromServices] IValidator<RefreshRequest> validator, CancellationToken ct)
    {
        if (request is not null)
        {
            await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        }

        var token = request?.RefreshToken ?? Request.Cookies[RefreshCookieName];
        var result = await sessions.RefreshAsync(token, ct).ConfigureAwait(false);
        return Ok(Deliver(result));
    }

    /// <summary>Sign out of this device.</summary>
    [HttpPost("logout")]
    [Authorize]
    [AllowWhenSuspended]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout([FromServices] ICurrentUser currentUser, CancellationToken ct)
    {
        if (currentUser.UserId is { } userId && CurrentSessionId() is { } sessionId)
        {
            await sessions.LogoutAsync(sessionId, userId, "Logout", ct).ConfigureAwait(false);
        }

        Response.Cookies.Delete(RefreshCookieName, RefreshCookieOptions(expires: null));
        return NoContent();
    }

    /// <summary>Who am I and what can I do. Works for restricted and suspended accounts too.</summary>
    [HttpGet("me")]
    [Authorize]
    [AllowWhenSuspended]
    [ProducesResponseType<MeResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<MeResponse>> Me([FromServices] ICurrentUser currentUser, CancellationToken ct)
    {
        var (userId, sessionId) = SignedIn(currentUser);
        return Ok(await accountSummary.GetMeAsync(userId, sessionId, ct).ConfigureAwait(false));
    }

    /// <summary>Switch the active role (e.g. customer ↔ worker on the website). Same session, new tokens.</summary>
    [HttpPut("me/active-role")]
    [Authorize]
    [ProducesResponseType<TokenBundle>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TokenBundle>> SwitchActiveRole(SwitchRoleRequest request,
        [FromServices] IValidator<SwitchRoleRequest> validator, [FromServices] ICurrentUser currentUser,
        CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var (userId, sessionId) = SignedIn(currentUser);
        var result = await sessions.SwitchActiveRoleAsync(userId, sessionId, request.Role!.Value, ct)
            .ConfigureAwait(false);
        return Ok(Deliver(result));
    }

    /// <summary>My devices that are still signed in.</summary>
    [HttpGet("sessions")]
    [Authorize]
    [ProducesResponseType<SessionList>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SessionList>> Sessions([FromServices] ICurrentUser currentUser, CancellationToken ct)
    {
        var (userId, sessionId) = SignedIn(currentUser);
        return Ok(await sessions.ListSessionsAsync(userId, sessionId, ct).ConfigureAwait(false));
    }

    /// <summary>Sign out another of my devices (or this one).</summary>
    [HttpPost("sessions/{sessionId:guid}/revoke")]
    [Authorize]
    [RequireIdempotencyKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokeSession(Guid sessionId, [FromServices] ICurrentUser currentUser,
        CancellationToken ct)
    {
        var (userId, _) = SignedIn(currentUser);
        await sessions.RevokeSessionAsync(userId, sessionId, ct).ConfigureAwait(false);
        return NoContent();
    }

    private static CookieOptions RefreshCookieOptions(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = RefreshCookiePath,
        Expires = expires,
    };

    private (long UserId, Guid SessionId) SignedIn(ICurrentUser currentUser) =>
        currentUser.UserId is { } userId && CurrentSessionId() is { } sessionId
            ? (userId, sessionId)
            : throw IdentityErrors.SignInRequired();

    /// <summary>Mobile apps get the refresh token in the body; web apps get an HttpOnly cookie instead.</summary>
    private TokenBundle Deliver(AuthResult result)
    {
        if (!result.IsWebApp)
        {
            return result.Tokens;
        }

        var expires = new DateTimeOffset(result.Tokens.RefreshTokenExpiresAtUtc, TimeSpan.Zero);
        Response.Cookies.Append(RefreshCookieName, result.RefreshToken, RefreshCookieOptions(expires));
        return result.Tokens with { RefreshToken = null };
    }

    private string? ClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString();

    private Guid? CurrentSessionId() =>
        Guid.TryParse(User.FindFirst(AuthClaims.Session)?.Value, out var id) ? id : null;
}
