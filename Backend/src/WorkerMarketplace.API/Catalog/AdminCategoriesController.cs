using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Catalog;
using WorkerMarketplace.Application.Catalog.Contracts;

namespace WorkerMarketplace.API.Catalog;

/// <summary>Admin editing of service categories. Needs permission <c>catalog.manage</c>.</summary>
[ApiController]
[ApiVersion(1)]
[Authorize(Policy = AccessPolicies.StaffPrefix + "catalog.manage")]
[Route(ApiRoutes.Prefix + "/admin/catalog")]
[Produces("application/json")]
public sealed class AdminCategoriesController(CategoryAdminService categories) : ControllerBase
{
    /// <summary>All categories. Staff who can manage pricing also see each category's commission.</summary>
    [HttpGet("categories")]
    public async Task<ActionResult<AdminCategoryList>> Categories(CancellationToken ct)
    {
        var includeCommission = User.HasClaim(AccessClaims.CurrentPermission, "pricing.manage");
        var list = await categories.CategoriesAsync(includeCommission, ct).ConfigureAwait(false);
        Response.SetETag(list.ListEtag);
        return Ok(list);
    }

    [HttpPost("categories")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminCategory>> CreateCategory(CategoryInput input,
        [FromServices] IValidator<CategoryInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var created = await categories.CreateCategoryAsync(input, ct).ConfigureAwait(false);
        Response.SetETag(created.Etag);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("categories/{id:guid}")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminCategory>> UpdateCategory(Guid id, CategoryInput input,
        [FromServices] IValidator<CategoryInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var updated = await categories.UpdateCategoryAsync(id, input, Request.IfMatch(), ct).ConfigureAwait(false);
        Response.SetETag(updated.Etag);
        return Ok(updated);
    }

    [HttpPut("categories/order")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminCategoryList>> ReorderCategories(ReorderRequest request,
        [FromServices] IValidator<ReorderRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var list = await categories.ReorderCategoriesAsync(request.OrderedIds!, Request.IfMatch(), ct)
            .ConfigureAwait(false);
        Response.SetETag(list.ListEtag);
        return Ok(list);
    }

    [HttpPost("categories/{id:guid}/activate")]
    [RequireIdempotencyKey]
    public Task<ActionResult<StateResult>> ActivateCategory(Guid id, StateChangeRequest request,
        [FromServices] IValidator<StateChangeRequest> validator, CancellationToken ct) =>
        SetActiveAsync(id, activate: true, request, validator, ct);

    [HttpPost("categories/{id:guid}/deactivate")]
    [RequireIdempotencyKey]
    public Task<ActionResult<StateResult>> DeactivateCategory(Guid id, StateChangeRequest request,
        [FromServices] IValidator<StateChangeRequest> validator, CancellationToken ct) =>
        SetActiveAsync(id, activate: false, request, validator, ct);

    private async Task<ActionResult<StateResult>> SetActiveAsync(Guid id, bool activate, StateChangeRequest request,
        IValidator<StateChangeRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var result = await categories.SetCategoryActiveAsync(id, activate, request.Reason!, Request.IfMatch(), ct)
            .ConfigureAwait(false);
        return Ok(result);
    }
}
