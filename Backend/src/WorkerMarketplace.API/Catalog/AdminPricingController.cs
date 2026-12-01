using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Catalog;
using WorkerMarketplace.Application.Catalog.Contracts;

namespace WorkerMarketplace.API.Catalog;

/// <summary>Price ranges and fees of services. Needs permission <c>pricing.manage</c>.</summary>
[ApiController]
[ApiVersion(1)]
[Authorize(Policy = AccessPolicies.StaffPrefix + "pricing.manage")]
[Route(ApiRoutes.Prefix + "/admin")]
[Produces("application/json")]
public sealed class AdminPricingController(PricingAdminService pricing) : ControllerBase
{
    [HttpGet("pricing-rules")]
    public async Task<ActionResult<PricingRuleList>> PricingRules([FromQuery] Guid? categoryId, CancellationToken ct) =>
        Ok(await pricing.RulesAsync(categoryId, ct).ConfigureAwait(false));

    /// <summary>Which providers' rates a new range would put outside it. Changes nothing.</summary>
    [HttpPost("pricing-rules/{serviceId:guid}/preview")]
    public async Task<ActionResult<PricePreview>> Preview(Guid serviceId, PricePreviewRequest request,
        [FromServices] IValidator<PricePreviewRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await pricing.PreviewAsync(serviceId, request, ct).ConfigureAwait(false));
    }

    [HttpPut("pricing-rules/{serviceId:guid}")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<PricingUpdateResult>> UpdatePricing(Guid serviceId, PricingUpdateRequest request,
        [FromServices] IValidator<PricingUpdateRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var result = await pricing.UpdateAsync(serviceId, request, Request.IfMatch(), ct).ConfigureAwait(false);
        Response.SetETag(result.Etag);
        return Ok(result);
    }
}
