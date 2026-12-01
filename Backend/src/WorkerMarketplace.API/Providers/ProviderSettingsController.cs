using System.Globalization;
using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Catalog;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.API.Providers;

/// <summary>Settings for approved providers, company admins and members (API_AUTH_CATALOG_PROVIDERS §7).</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/provider")]
[Produces("application/json")]
public sealed class ProviderSettingsController(ProviderSettings settings, IAuthorizationService authorization) : ControllerBase
{
    [HttpGet("profile")]
    [Authorize(Policy = AccessPolicies.Provider)]
    public async Task<ActionResult<ProviderProfile>> Profile(CancellationToken ct) => Tagged(await settings.ProfileAsync(ct).ConfigureAwait(false), x => x.Etag);

    [HttpPut("profile")]
    [Authorize(Policy = AccessPolicies.Provider)]
    public async Task<ActionResult<ProviderProfile>> UpdateProfile(ProfileInput input, [FromServices] IValidator<ProfileInput> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Tagged(await settings.UpdateProfileAsync(input, IfMatch, ct).ConfigureAwait(false), x => x.Etag);
    }

    [HttpGet("services")]
    [Authorize(Policy = AccessPolicies.Provider)]
    public async Task<ActionResult<OfferedServices>> Services(CancellationToken ct) => Tagged(await settings.ServicesAsync(ct).ConfigureAwait(false), x => x.Etag);

    [HttpPut("services")]
    [Authorize(Policy = AccessPolicies.Provider)]
    public async Task<ActionResult<OfferedServices>> UpdateServices(ServicesUpdate input, [FromServices] IValidator<ServicesUpdate> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Tagged(await settings.UpdateServicesAsync(input, IfMatch, ct).ConfigureAwait(false), x => x.Etag);
    }

    [HttpPut("rates")]
    [Authorize(Policy = AccessPolicies.Provider)]
    public async Task<ActionResult<OfferedServices>> UpdateRates(RatesInput input, [FromServices] IValidator<RatesInput> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Tagged(await settings.UpdateRatesAsync(input, IfMatch, ct).ConfigureAwait(false), x => x.Etag);
    }

    [HttpGet("areas")]
    [Authorize(Policy = AccessPolicies.Provider)]
    public async Task<ActionResult<ServiceAreas>> Areas(CancellationToken ct) => Tagged(await settings.AreasAsync(ct).ConfigureAwait(false), x => x.Etag);

    [HttpPut("areas")]
    [Authorize(Policy = AccessPolicies.Provider)]
    public async Task<ActionResult<ServiceAreas>> UpdateAreas(AreasInput input, [FromServices] IValidator<AreasInput> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Tagged(await settings.UpdateAreasAsync(input, IfMatch, ct).ConfigureAwait(false), x => x.Etag);
    }

    /// <summary>?scope=Provider (individual/company hours) or Self (a member's own hours). Members always get Self.</summary>
    [HttpGet("availability")]
    [Authorize]
    public async Task<ActionResult<WeeklyAvailability>> Availability([FromQuery] string? scope, CancellationToken ct)
    {
        var self = await HoursScopeAsync(scope).ConfigureAwait(false);
        return Tagged(await settings.AvailabilityAsync(self, ct).ConfigureAwait(false), x => x.Etag);
    }

    [HttpPut("availability")]
    [Authorize]
    public async Task<ActionResult<WeeklyAvailability>> UpdateAvailability([FromQuery] string? scope, AvailabilityUpdate input,
        [FromServices] IValidator<AvailabilityUpdate> v, CancellationToken ct)
    {
        var self = await HoursScopeAsync(scope).ConfigureAwait(false);
        await v.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Tagged(await settings.UpdateAvailabilityAsync(self, input, IfMatch, ct).ConfigureAwait(false), x => x.Etag);
    }

    [HttpGet("days-off")]
    [Authorize]
    public async Task<ActionResult<DaysOffList>> DaysOff([FromQuery] string? scope, [FromQuery] string? from, [FromQuery] string? to, CancellationToken ct)
    {
        var company = await DaysOffScopeAsync(scope).ConfigureAwait(false);
        return Ok(await settings.DaysOffAsync(company, Date(from, "from"), Date(to, "to"), ct).ConfigureAwait(false));
    }

    [HttpPost("days-off")]
    [Authorize]
    [RequireIdempotencyKey]
    public async Task<ActionResult<DaysOffAdded>> AddDaysOff(DayOffInput input, [FromServices] IValidator<DayOffInput> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        await DaysOffScopeAsync(input.Scope).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, await settings.AddDaysOffAsync(input, ct).ConfigureAwait(false));
    }

    [HttpDelete("days-off/{id:guid}")]
    [Authorize]
    public async Task<IActionResult> RemoveDayOff(Guid id, CancellationToken ct)
    {
        var isWorker = await PassesAsync(AccessPolicies.ProviderWorker).ConfigureAwait(false);
        var isCompanyAdmin = await PassesAsync(AccessPolicies.CompanyAdmin).ConfigureAwait(false);
        if (!isWorker && !isCompanyAdmin)
        {
            throw Forbidden();
        }

        await settings.RemoveDayOffAsync(id, isCompanyAdmin, ct).ConfigureAwait(false);
        return NoContent();
    }

    [HttpGet("duty-status")]
    [Authorize(Policy = AccessPolicies.ProviderWorker)]
    public async Task<ActionResult<DutyStatus>> Duty(CancellationToken ct) => Tagged(await settings.DutyAsync(ct).ConfigureAwait(false), x => x.Etag);

    [HttpPut("duty-status")]
    [Authorize(Policy = AccessPolicies.ProviderWorker)]
    public async Task<ActionResult<DutyStatus>> UpdateDuty(DutyInput input, [FromServices] IValidator<DutyInput> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Tagged(await settings.UpdateDutyAsync(input, IfMatch, ct).ConfigureAwait(false), x => x.Etag);
    }

    // ---------- scope rules ----------

    /// <summary>Provider scope needs the Provider rule; Self needs ProviderWorker. Company members always get Self.</summary>
    private async Task<bool> HoursScopeAsync(string? scope)
    {
        var isMember = User.FindFirst(AuthClaims.Role)?.Value == nameof(RoleId.CompanyMember);
        var self = scope switch
        {
            "Self" => true,
            "Provider" => isMember ? throw Forbidden() : false,
            null or "" => isMember,
            _ => throw CatalogController.QueryInvalid("scope", "INVALID_FORMAT"),
        };
        await RequireAsync(self ? AccessPolicies.ProviderWorker : AccessPolicies.Provider).ConfigureAwait(false);
        return self;
    }

    /// <summary>Self (default) needs ProviderWorker; Company (closed days) needs CompanyAdmin.</summary>
    private async Task<bool> DaysOffScopeAsync(string? scope)
    {
        var company = scope switch
        {
            null or "" or "Self" => false,
            "Company" => true,
            _ => throw CatalogController.QueryInvalid("scope", "INVALID_FORMAT"),
        };
        await RequireAsync(company ? AccessPolicies.CompanyAdmin : AccessPolicies.ProviderWorker).ConfigureAwait(false);
        return company;
    }

    private async Task<bool> PassesAsync(string policy) =>
        (await authorization.AuthorizeAsync(User, HttpContext, policy).ConfigureAwait(false)).Succeeded;

    /// <summary>Checks a policy chosen at run time; a failure answers like the policy check would (with its code).</summary>
    private async Task RequireAsync(string policy)
    {
        var result = await authorization.AuthorizeAsync(User, HttpContext, policy).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            var reasons = result.Failure?.FailureReasons.Select(r => r.Message).ToHashSet() ?? [];
            var code = new[] { ErrorCodes.AccountSuspended, ErrorCodes.AccountRestricted, ErrorCodes.Forbidden, ErrorCodes.ProviderNotApproved }
                .FirstOrDefault(reasons.Contains) ?? ErrorCodes.Forbidden;
            throw new AppException(ErrorKind.Forbidden, code, "You don't have access to this.");
        }
    }

    private static AppException Forbidden() => new(ErrorKind.Forbidden, ErrorCodes.Forbidden, "You don't have access to this.");

    private ActionResult<T> Tagged<T>(T value, Func<T, string> etag)
    {
        Response.Headers.ETag = "\"" + etag(value) + "\"";
        return Ok(value);
    }

    private string? IfMatch => Request.Headers.IfMatch.ToString() is { Length: > 0 } value ? value : null;

    private static DateOnly? Date(string? text, string field) =>
        string.IsNullOrEmpty(text) ? null
        : DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d
        : throw CatalogController.QueryInvalid(field, "INVALID_FORMAT");
}
