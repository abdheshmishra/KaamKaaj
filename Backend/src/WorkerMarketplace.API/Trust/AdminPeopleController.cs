using System.Security.Claims;
using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Trust;
using WorkerMarketplace.Application.Trust.Contracts;

namespace WorkerMarketplace.API.Trust;

/// <summary>
/// Admin pages for users, providers and companies (§7, AD-07). Searches take their text in the body so it never
/// appears in URLs or request logs. Extra parts of a page (payments, flags) follow the caller's other permissions.
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/admin")]
[Produces("application/json")]
public sealed class AdminPeopleController(
    AdminUserQueries users,
    AdminProviderQueries providers,
    AccountRestrictionService restrictions) : ControllerBase
{
    private const string View = AccessPolicies.StaffPrefix + "users.view";
    private const string Restrict = AccessPolicies.StaffPrefix + "users.restrict";

    [HttpPost("users/search")]
    [Authorize(Policy = View)]
    public async Task<ActionResult<AdminUserList>> SearchUsers(UserSearchRequest request,
        [FromServices] IValidator<UserSearchRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await users.SearchAsync(request, ct).ConfigureAwait(false));
    }

    [HttpGet("users/{id:guid}")]
    [Authorize(Policy = View)]
    public async Task<ActionResult<AdminUserDetail>> UserDetail(Guid id, [FromQuery] string? include, CancellationToken ct)
    {
        var parts = (include ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.Ordinal);
        if (parts.Except(["bookings", "cases", "payments", "flags"]).Any())
        {
            throw QueryErrors.QueryInvalid("include", "INVALID_VALUE");
        }

        var detail = await users.DetailAsync(id, parts, StaffViews.Of(User), ct).ConfigureAwait(false);
        Response.SetETag(detail.Etag);
        return Ok(detail);
    }

    [HttpPost("users/{id:guid}/reveal-phone")]
    [Authorize(Policy = View)]
    public async Task<ActionResult<RevealedPhone>> RevealPhone(Guid id, RevealPhoneRequest request,
        [FromServices] IValidator<RevealPhoneRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var phone = await users.RevealPhoneAsync(id, request, ct).ConfigureAwait(false);
        Response.Headers.CacheControl = "no-store";
        return Ok(phone);
    }

    [HttpPost("users/{id:guid}/restrict")]
    [Authorize(Policy = Restrict)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<UserRestricted>> RestrictUser(Guid id, RestrictUserRequest request,
        [FromServices] IValidator<RestrictUserRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var result = await restrictions.RestrictAsync(id, Request.IfMatch(), request, ct).ConfigureAwait(false);
        Response.SetETag(result.Etag);
        return Ok(result);
    }

    [HttpPost("users/{id:guid}/suspend")]
    [Authorize(Policy = Restrict)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<Suspended>> SuspendUser(Guid id, SuspendRequest request,
        [FromServices] IValidator<SuspendRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var result = await restrictions.SuspendAsync(id, Request.IfMatch(), request,
            StaffViews.Of(User).CancelBookings, ct).ConfigureAwait(false);
        Response.SetETag(result.Etag);
        return Ok(result);
    }

    [HttpPost("users/{id:guid}/reactivate")]
    [Authorize(Policy = Restrict)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<Reactivated>> ReactivateUser(Guid id, LiftRequest request,
        [FromServices] IValidator<LiftRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var result = await restrictions.ReactivateUserAsync(id, Request.IfMatch(), request, ct).ConfigureAwait(false);
        Response.SetETag(result.Etag);
        return Ok(result);
    }

    [HttpPost("providers/search")]
    [Authorize(Policy = View)]
    public async Task<ActionResult<AdminProviderList>> SearchProviders(ProviderSearchRequest request,
        [FromServices] IValidator<ProviderSearchRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await providers.SearchAsync(request, ct).ConfigureAwait(false));
    }

    [HttpGet("providers/{id:guid}")]
    [Authorize(Policy = View)]
    public async Task<ActionResult<AdminProviderDetail>> ProviderDetail(Guid id, CancellationToken ct)
    {
        var detail = await providers.DetailAsync(id, StaffViews.Of(User), ct).ConfigureAwait(false);
        Response.SetETag(detail.Etag);
        return Ok(detail);
    }

    [HttpPost("providers/{id:guid}/suspend")]
    [Authorize(Policy = Restrict)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<Suspended>> SuspendProvider(Guid id, ProviderSuspendRequest request,
        [FromServices] IValidator<ProviderSuspendRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var result = await restrictions.SuspendProviderAsync(id, Request.IfMatch(), request,
            StaffViews.Of(User).CancelBookings, ct).ConfigureAwait(false);
        Response.SetETag(result.Etag);
        return Ok(result);
    }

    [HttpPost("providers/{id:guid}/reactivate")]
    [Authorize(Policy = Restrict)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<Reactivated>> ReactivateProvider(Guid id, LiftRequest request,
        [FromServices] IValidator<LiftRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var result = await restrictions.ReactivateProviderAsync(id, Request.IfMatch(), request, ct).ConfigureAwait(false);
        Response.SetETag(result.Etag);
        return Ok(result);
    }
}

/// <summary>The caller's other staff permissions, read from the current permission claims.</summary>
internal static class StaffViews
{
    public static StaffView Of(ClaimsPrincipal user) => new(
        Has(user, "payments.view"), Has(user, "fraud.manage"), Has(user, "users.restrict"), Has(user, "bookings.cancel"),
        Has(user, "bookings.complete-manual"));

    public static bool Has(ClaimsPrincipal user, string permission) =>
        user.FindAll(AccessClaims.CurrentPermission).Any(claim => claim.Value == permission);
}
