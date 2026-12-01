using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Application.Discovery.Contracts;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.API.Providers;

/// <summary>Settings for approved providers, company admins and company members.</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/provider")]
[Produces("application/json")]
public sealed class ProviderSettingsController(
    ProviderProfileService profiles,
    ProviderOfferingsService offerings,
    ProviderScheduleService schedule,
    PublicProviderService publicProfiles,
    IAuthorizationService authorization) : ProviderControllerBase
{
    /// <summary>The caller's profile exactly as customers see it, with whether it is listed and why not bookable.</summary>
    [HttpGet("public-preview")]
    [Authorize(Policy = AccessPolicies.Provider)]
    public async Task<ActionResult<PublicProviderProfile>> PublicPreview(CancellationToken ct) =>
        Ok(await publicProfiles.PreviewMineAsync(RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));

    [HttpGet("profile")]
    [Authorize(Policy = AccessPolicies.Provider)]
    public async Task<ActionResult<ProviderProfile>> Profile(CancellationToken ct)
    {
        var profile = await profiles.GetProfileAsync(ct).ConfigureAwait(false);
        return OkWithETag(profile, profile.Etag);
    }

    [HttpPut("profile")]
    [Authorize(Policy = AccessPolicies.Provider)]
    public async Task<ActionResult<ProviderProfile>> UpdateProfile(ProfileInput input,
        [FromServices] IValidator<ProfileInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var profile = await profiles.UpdateProfileAsync(input, IfMatch, ct).ConfigureAwait(false);
        return OkWithETag(profile, profile.Etag);
    }

    [HttpGet("services")]
    [Authorize(Policy = AccessPolicies.Provider)]
    public async Task<ActionResult<OfferedServices>> Services(CancellationToken ct)
    {
        var services = await offerings.GetServicesAsync(ct).ConfigureAwait(false);
        return OkWithETag(services, services.Etag);
    }

    [HttpPut("services")]
    [Authorize(Policy = AccessPolicies.Provider)]
    public async Task<ActionResult<OfferedServices>> UpdateServices(ServicesUpdate input,
        [FromServices] IValidator<ServicesUpdate> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var services = await offerings.UpdateServicesAsync(input, IfMatch, ct).ConfigureAwait(false);
        return OkWithETag(services, services.Etag);
    }

    [HttpPut("rates")]
    [Authorize(Policy = AccessPolicies.Provider)]
    public async Task<ActionResult<OfferedServices>> UpdateRates(RatesInput input,
        [FromServices] IValidator<RatesInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var services = await offerings.UpdateRatesAsync(input, IfMatch, ct).ConfigureAwait(false);
        return OkWithETag(services, services.Etag);
    }

    [HttpGet("areas")]
    [Authorize(Policy = AccessPolicies.Provider)]
    public async Task<ActionResult<ServiceAreas>> Areas(CancellationToken ct)
    {
        var areas = await offerings.GetAreasAsync(ct).ConfigureAwait(false);
        return OkWithETag(areas, areas.Etag);
    }

    [HttpPut("areas")]
    [Authorize(Policy = AccessPolicies.Provider)]
    public async Task<ActionResult<ServiceAreas>> UpdateAreas(AreasInput input,
        [FromServices] IValidator<AreasInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var areas = await offerings.UpdateAreasAsync(input, IfMatch, ct).ConfigureAwait(false);
        return OkWithETag(areas, areas.Etag);
    }

    /// <summary>
    /// ?scope=Provider (individual or company hours) or Self (a member's own hours). Members always get Self.
    /// </summary>
    [HttpGet("availability")]
    [Authorize]
    public async Task<ActionResult<WeeklyAvailability>> Availability([FromQuery] string? scope, CancellationToken ct)
    {
        var self = await HoursScopeAsync(scope).ConfigureAwait(false);
        var hours = await schedule.GetWeeklyHoursAsync(self, ct).ConfigureAwait(false);
        return OkWithETag(hours, hours.Etag);
    }

    [HttpPut("availability")]
    [Authorize]
    public async Task<ActionResult<WeeklyAvailability>> UpdateAvailability([FromQuery] string? scope,
        AvailabilityUpdate input, [FromServices] IValidator<AvailabilityUpdate> validator, CancellationToken ct)
    {
        var self = await HoursScopeAsync(scope).ConfigureAwait(false);
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var hours = await schedule.UpdateWeeklyHoursAsync(self, input, IfMatch, ct).ConfigureAwait(false);
        return OkWithETag(hours, hours.Etag);
    }

    [HttpGet("days-off")]
    [Authorize]
    public async Task<ActionResult<DaysOffList>> DaysOff([FromQuery] string? scope, [FromQuery] string? from,
        [FromQuery] string? to, CancellationToken ct)
    {
        var company = await DaysOffScopeAsync(scope).ConfigureAwait(false);
        var daysOff = await schedule.GetDaysOffAsync(company, ParseDate(from, "from"), ParseDate(to, "to"), ct)
            .ConfigureAwait(false);
        return Ok(daysOff);
    }

    [HttpPost("days-off")]
    [Authorize]
    [RequireIdempotencyKey]
    public async Task<ActionResult<DaysOffAdded>> AddDaysOff(DayOffInput input,
        [FromServices] IValidator<DayOffInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        await DaysOffScopeAsync(input.Scope).ConfigureAwait(false);
        var added = await schedule.AddDaysOffAsync(input, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, added);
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

        await schedule.RemoveDayOffAsync(id, isCompanyAdmin, ct).ConfigureAwait(false);
        return NoContent();
    }

    [HttpGet("duty-status")]
    [Authorize(Policy = AccessPolicies.ProviderWorker)]
    public async Task<ActionResult<DutyStatus>> Duty(CancellationToken ct)
    {
        var duty = await schedule.GetDutyAsync(ct).ConfigureAwait(false);
        return OkWithETag(duty, duty.Etag);
    }

    [HttpPut("duty-status")]
    [Authorize(Policy = AccessPolicies.ProviderWorker)]
    public async Task<ActionResult<DutyStatus>> UpdateDuty(DutyInput input,
        [FromServices] IValidator<DutyInput> validator,
        CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var duty = await schedule.UpdateDutyAsync(input, IfMatch, ct).ConfigureAwait(false);
        return OkWithETag(duty, duty.Etag);
    }

    /// <summary>
    /// Provider scope needs the Provider policy; Self needs ProviderWorker. Company members always get Self.
    /// Returns true for Self.
    /// </summary>
    private async Task<bool> HoursScopeAsync(string? scope)
    {
        var isMember = User.FindFirst(AuthClaims.Role)?.Value == nameof(RoleId.CompanyMember);
        var self = scope switch
        {
            "Self" => true,
            "Provider" => isMember ? throw Forbidden() : false,
            null or "" => isMember,
            _ => throw QueryErrors.QueryInvalid("scope", "INVALID_FORMAT"),
        };
        await RequireAsync(self ? AccessPolicies.ProviderWorker : AccessPolicies.Provider).ConfigureAwait(false);
        return self;
    }

    /// <summary>
    /// Self (the default) needs ProviderWorker; Company (closed days) needs CompanyAdmin. Returns true for Company.
    /// </summary>
    private async Task<bool> DaysOffScopeAsync(string? scope)
    {
        var company = scope switch
        {
            null or "" or "Self" => false,
            "Company" => true,
            _ => throw QueryErrors.QueryInvalid("scope", "INVALID_FORMAT"),
        };
        await RequireAsync(company ? AccessPolicies.CompanyAdmin : AccessPolicies.ProviderWorker).ConfigureAwait(false);
        return company;
    }

    private async Task<bool> PassesAsync(string policy) =>
        (await authorization.AuthorizeAsync(User, HttpContext, policy).ConfigureAwait(false)).Succeeded;

    /// <summary>
    /// Checks a policy chosen at run time; a failure answers as the policy check would (with its code).
    /// </summary>
    private async Task RequireAsync(string policy)
    {
        var result = await authorization.AuthorizeAsync(User, HttpContext, policy).ConfigureAwait(false);
        if (result.Succeeded)
        {
            return;
        }

        var reasons = result.Failure?.FailureReasons.Select(r => r.Message).ToHashSet() ?? [];
        string[] knownCodes =
            [
                ErrorCodes.AccountSuspended, ErrorCodes.AccountRestricted, ErrorCodes.Forbidden,
                ErrorCodes.ProviderNotApproved,
            ];
        var code = knownCodes.FirstOrDefault(reasons.Contains) ?? ErrorCodes.Forbidden;
        throw new AppException(ErrorKind.Forbidden, code, "You don't have access to this.");
    }

    private static AppException Forbidden() =>
        new(ErrorKind.Forbidden, ErrorCodes.Forbidden, "You don't have access to this.");
}
