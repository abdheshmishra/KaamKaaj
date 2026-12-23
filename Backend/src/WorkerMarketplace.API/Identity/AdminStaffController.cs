using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.API.Payments;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.API.Identity;

/// <summary>Staff accounts and the permission catalogue (§15, AD-16). Needs <c>staff.manage</c>.</summary>
[ApiController]
[ApiVersion(1)]
[Authorize(Policy = AccessPolicies.StaffPrefix + "staff.manage")]
[Route(ApiRoutes.Prefix + "/admin")]
[Produces("application/json")]
public sealed class AdminStaffController(StaffAdminService staff) : ControllerBase
{
    [HttpGet("permissions")]
    public async Task<ActionResult<PermissionCatalogue>> Permissions(CancellationToken ct) =>
        Ok(await staff.PermissionsAsync(ct).ConfigureAwait(false));

    [HttpGet("staff")]
    public async Task<ActionResult<StaffList>> List([FromQuery] string? role, [FromQuery] string? status,
        [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct)
    {
        if (role is not null and not (StaffRoles.Admin or StaffRoles.SupportAgent))
        {
            throw QueryErrors.QueryInvalid("role", "INVALID_VALUE");
        }

        UserStatus? wanted = status switch
        {
            null or "" => null,
            "Active" => UserStatus.Active,
            "Deactivated" => UserStatus.Deactivated,
            _ => throw QueryErrors.QueryInvalid("status", "INVALID_VALUE"),
        };
        return Ok(await staff.ListAsync(role, wanted, ProviderMoneyController.PageOf(page),
            ProviderMoneyController.SizeOf(pageSize), ct).ConfigureAwait(false));
    }

    [HttpPost("staff")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<StaffCreated>> Create(StaffCreateInput input,
        [FromServices] IValidator<StaffCreateInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var created = await staff.CreateAsync(input, ct).ConfigureAwait(false);
        Response.SetETag(created.Staff.Etag);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpGet("staff/{id:guid}")]
    public async Task<ActionResult<StaffDetail>> Detail(Guid id, CancellationToken ct)
    {
        var detail = await staff.DetailAsync(id, ct).ConfigureAwait(false);
        Response.SetETag(detail.Etag);
        return Ok(detail);
    }

    [HttpPut("staff/{id:guid}")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<StaffUpdated>> Update(Guid id, StaffUpdateInput input,
        [FromServices] IValidator<StaffUpdateInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var updated = await staff.UpdateAsync(id, Request.IfMatch(), input, ct).ConfigureAwait(false);
        Response.SetETag(updated.Staff.Etag);
        return Ok(updated);
    }

    [HttpPost("staff/{id:guid}/deactivate")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<StaffDeactivated>> Deactivate(Guid id, StaffReasonInput input,
        [FromServices] IValidator<StaffReasonInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var result = await staff.DeactivateAsync(id, Request.IfMatch(), input, ct).ConfigureAwait(false);
        Response.SetETag(result.Etag);
        return Ok(result);
    }

    [HttpPost("staff/{id:guid}/reactivate")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<StaffReactivated>> Reactivate(Guid id, StaffReasonInput input,
        [FromServices] IValidator<StaffReasonInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var result = await staff.ReactivateAsync(id, Request.IfMatch(), input, ct).ConfigureAwait(false);
        Response.SetETag(result.Etag);
        return Ok(result);
    }

    [HttpPost("staff/{id:guid}/reset-password")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<StaffPasswordReset>> ResetPassword(Guid id, StaffReasonInput input,
        [FromServices] IValidator<StaffReasonInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await staff.ResetPasswordAsync(id, input, ct).ConfigureAwait(false));
    }
}
