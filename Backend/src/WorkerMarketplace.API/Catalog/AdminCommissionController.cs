using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Catalog;
using WorkerMarketplace.Application.Catalog.Contracts;

namespace WorkerMarketplace.API.Catalog;

/// <summary>Commission per category. Needs permission <c>pricing.manage</c>.</summary>
[ApiController]
[ApiVersion(1)]
[Authorize(Policy = AccessPolicies.StaffPrefix + "pricing.manage")]
[Route(ApiRoutes.Prefix + "/admin")]
[Produces("application/json")]
public sealed class AdminCommissionController(CommissionAdminService commission) : ControllerBase
{
    [HttpGet("commission-rules")]
    public async Task<ActionResult<CommissionList>> Commission(CancellationToken ct) =>
        Ok(await commission.CommissionAsync(ct).ConfigureAwait(false));

    /// <summary>Starts a new commission for a category (the current one ends now).</summary>
    [HttpPost("commission-rules")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CommissionChangeResult>> ChangeCommission(CommissionChangeRequest request,
        [FromServices] IValidator<CommissionChangeRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var ifNoneMatch = Request.HeaderOrNull("If-None-Match");
        var result = await commission.ChangeCommissionAsync(request, Request.IfMatch(), ifNoneMatch, ct)
            .ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpGet("commission-rules/{categoryId:guid}/history")]
    public async Task<ActionResult<CommissionHistory>> CommissionHistory(Guid categoryId, CancellationToken ct) =>
        Ok(await commission.CommissionHistoryAsync(categoryId, ct).ConfigureAwait(false));
}
