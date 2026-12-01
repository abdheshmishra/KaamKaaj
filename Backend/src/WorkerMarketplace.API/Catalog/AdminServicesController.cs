using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Catalog;
using WorkerMarketplace.Application.Catalog.Contracts;

namespace WorkerMarketplace.API.Catalog;

/// <summary>Admin editing of services. Needs permission <c>catalog.manage</c>.</summary>
[ApiController]
[ApiVersion(1)]
[Authorize(Policy = AccessPolicies.StaffPrefix + "catalog.manage")]
[Route(ApiRoutes.Prefix + "/admin/catalog")]
[Produces("application/json")]
public sealed class AdminServicesController(ServiceAdminService services) : ControllerBase
{
    /// <summary>Services, optionally filtered. With a category, the ETag is the one a reorder must send.</summary>
    [HttpGet("services")]
    public async Task<ActionResult<AdminServiceList>> Services([FromQuery] Guid? categoryId,
        [FromQuery] string? status, [FromQuery] string? name, CancellationToken ct)
    {
        bool? active = status switch
        {
            null or "" => null,
            "Active" => true,
            "Inactive" => false,
            _ => throw QueryErrors.QueryInvalid("status", "INVALID_FORMAT"),
        };
        if (categoryId is { } id)
        {
            Response.SetETag(await services.ServicesListETagAsync(id, ct).ConfigureAwait(false));
        }

        return Ok(await services.ServicesAsync(categoryId, active, name, ct).ConfigureAwait(false));
    }

    [HttpGet("services/{id:guid}")]
    public async Task<ActionResult<AdminServiceDetail>> Service(Guid id, CancellationToken ct)
    {
        var detail = await services.ServiceAsync(id, ct).ConfigureAwait(false);
        Response.SetETag(detail.Etag);
        return Ok(detail);
    }

    [HttpPost("services")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminServiceDetail>> CreateService(ServiceInput input,
        [FromServices] IValidator<ServiceInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var created = await services.CreateServiceAsync(input, ct).ConfigureAwait(false);
        Response.SetETag(created.Etag);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("services/{id:guid}")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminServiceDetail>> UpdateService(Guid id, ServiceInput input,
        [FromServices] IValidator<ServiceInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var updated = await services.UpdateServiceAsync(id, input, Request.IfMatch(), ct).ConfigureAwait(false);
        Response.SetETag(updated.Etag);
        return Ok(updated);
    }

    [HttpPut("services/order")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminServiceList>> ReorderServices(ServiceReorderRequest request,
        [FromServices] IValidator<ServiceReorderRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var categoryId = request.CategoryId!.Value;
        var list = await services.ReorderServicesAsync(categoryId, request.OrderedIds!, Request.IfMatch(), ct)
            .ConfigureAwait(false);
        Response.SetETag(await services.ServicesListETagAsync(categoryId, ct).ConfigureAwait(false));
        return Ok(list);
    }

    [HttpPost("services/{id:guid}/activate")]
    [RequireIdempotencyKey]
    public Task<ActionResult<StateResult>> ActivateService(Guid id, StateChangeRequest request,
        [FromServices] IValidator<StateChangeRequest> validator, CancellationToken ct) =>
        SetActiveAsync(id, activate: true, request, validator, ct);

    [HttpPost("services/{id:guid}/deactivate")]
    [RequireIdempotencyKey]
    public Task<ActionResult<StateResult>> DeactivateService(Guid id, StateChangeRequest request,
        [FromServices] IValidator<StateChangeRequest> validator, CancellationToken ct) =>
        SetActiveAsync(id, activate: false, request, validator, ct);

    private async Task<ActionResult<StateResult>> SetActiveAsync(Guid id, bool activate, StateChangeRequest request,
        IValidator<StateChangeRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var result = await services.SetServiceActiveAsync(id, activate, request.Reason!, Request.IfMatch(), ct)
            .ConfigureAwait(false);
        return Ok(result);
    }
}
