using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.API.Providers;
using WorkerMarketplace.Application.Companies;
using WorkerMarketplace.Application.Companies.Contracts;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.API.Companies;

/// <summary>The company admin's company details and team. Everything is limited to the admin's own company.</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/company")]
[Produces("application/json")]
[Authorize(Policy = AccessPolicies.CompanyAdmin)]
public sealed class CompanyController(CompanyProfileService profiles, CompanyTeamService team)
    : ProviderControllerBase
{
    [HttpGet("profile")]
    public async Task<ActionResult<CompanyProfileView>> Profile(CancellationToken ct)
    {
        var profile = await profiles.GetAsync(ct).ConfigureAwait(false);
        return OkWithETag(profile, profile.Etag);
    }

    [HttpPut("profile")]
    public async Task<ActionResult<CompanyProfileView>> UpdateProfile(CompanyProfileInput input,
        [FromServices] IValidator<CompanyProfileInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var profile = await profiles.UpdateAsync(input, IfMatch, ct).ConfigureAwait(false);
        return OkWithETag(profile, profile.Etag);
    }

    /// <summary>Members and open invitations. <c>?status=Active|PendingKyc|Invited|Deactivated</c>.</summary>
    [HttpGet("members")]
    public async Task<ActionResult<CompanyTeam>> Members([FromQuery] string? status, [FromQuery] Guid? forBookingId,
        CancellationToken ct)
    {
        if (status is not null && !CompanyTeamService.StatusFilters.Contains(status))
        {
            throw QueryErrors.QueryInvalid("status", "INVALID_VALUE");
        }

        if (forBookingId is not null)
        {
            // Who can take a booking is worked out once bookings exist; until then no booking can be found.
            throw AppException.NotFound();
        }

        return Ok(await team.GetTeamAsync(status, ct).ConfigureAwait(false));
    }

    [HttpPost("members/{memberId:guid}/deactivate")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<MemberItem>> Deactivate(Guid memberId, DeactivateMemberRequest request,
        [FromServices] IValidator<DeactivateMemberRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await team.DeactivateAsync(memberId, request, ct).ConfigureAwait(false));
    }
}
