using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity;
using WorkerMarketplace.Application.Catalog;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.API.Catalog;

/// <summary>Public catalog: categories, services, detail, keyword search (API_AUTH_CATALOG_PROVIDERS §3). No sign-in.</summary>
[ApiController]
[ApiVersion(1)]
[AllowAnonymous]
[Route(ApiRoutes.Prefix + "/catalog")]
[Produces("application/json")]
public sealed class CatalogController(PublicCatalog catalog) : ControllerBase
{
    [HttpGet("categories")]
    public async Task<ActionResult<CategoryList>> Categories(CancellationToken ct) =>
        Ok(await catalog.CategoriesAsync(RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));

    [HttpGet("categories/{categoryId:guid}/services")]
    public async Task<ActionResult<CategoryServices>> Services(Guid categoryId, [FromQuery] string? bookingMode, CancellationToken ct)
    {
        BookingMode? mode = null;
        if (!string.IsNullOrEmpty(bookingMode))
        {
            if (!Enum.TryParse<BookingMode>(bookingMode, ignoreCase: false, out var parsed) || parsed == BookingMode.Both)
            {
                throw QueryInvalid("bookingMode", "INVALID_FORMAT");
            }

            mode = parsed;
        }

        return Ok(await catalog.ServicesAsync(categoryId, mode, RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));
    }

    [HttpGet("services/{serviceId:guid}")]
    public async Task<ActionResult<ServiceDetail>> Service(Guid serviceId, CancellationToken ct) =>
        Ok(await catalog.ServiceAsync(serviceId, RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));

    [HttpGet("search")]
    public async Task<ActionResult<CatalogSearchResult>> Search([FromQuery] string? q, [FromQuery] int? limit, CancellationToken ct)
    {
        var text = q?.Trim() ?? "";
        if (text.Length < 2)
        {
            throw QueryInvalid("q", "MIN_LENGTH");
        }

        if (text.Length > 100)
        {
            throw QueryInvalid("q", "MAX_LENGTH");
        }

        if (limit is < 1 or > 50)
        {
            throw QueryInvalid("limit", "OUT_OF_RANGE");
        }

        return Ok(await catalog.SearchAsync(text, limit ?? 20, RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));
    }

    internal static AppException QueryInvalid(string field, string code) =>
        new(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, "Please check the request.",
            new Dictionary<string, string[]> { [field] = [code] });
}

/// <summary>Admin catalog editing (API_PAYMENTS_ADMIN_SUPPORT §6). Permission <c>catalog.manage</c>.</summary>
[ApiController]
[ApiVersion(1)]
[Authorize(Policy = AccessPolicies.StaffPrefix + "catalog.manage")]
[Route(ApiRoutes.Prefix + "/admin/catalog")]
[Produces("application/json")]
public sealed class AdminCatalogController(CatalogAdmin admin) : ControllerBase
{
    // ---- categories ----

    [HttpGet("categories")]
    public async Task<ActionResult<AdminCategoryList>> Categories(CancellationToken ct)
    {
        var includeCommission = User.HasClaim(AccessClaims.CurrentPermission, "pricing.manage");
        var list = await admin.CategoriesAsync(includeCommission, ct).ConfigureAwait(false);
        SetETag(list.ListEtag);
        return Ok(list);
    }

    [HttpPost("categories")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminCategory>> CreateCategory(CategoryInput input, [FromServices] IValidator<CategoryInput> v,
        CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var created = await admin.CreateCategoryAsync(input, ct).ConfigureAwait(false);
        SetETag(created.Etag);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("categories/{id:guid}")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminCategory>> UpdateCategory(Guid id, CategoryInput input,
        [FromServices] IValidator<CategoryInput> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var updated = await admin.UpdateCategoryAsync(id, input, IfMatch, ct).ConfigureAwait(false);
        SetETag(updated.Etag);
        return Ok(updated);
    }

    [HttpPut("categories/order")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminCategoryList>> ReorderCategories(ReorderRequest request,
        [FromServices] IValidator<ReorderRequest> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var list = await admin.ReorderCategoriesAsync(request.OrderedIds!, IfMatch, ct).ConfigureAwait(false);
        SetETag(list.ListEtag);
        return Ok(list);
    }

    [HttpPost("categories/{id:guid}/activate")]
    [RequireIdempotencyKey]
    public Task<ActionResult<StateResult>> ActivateCategory(Guid id, StateChangeRequest request,
        [FromServices] IValidator<StateChangeRequest> v, CancellationToken ct) =>
        ChangeState(request, v, r => admin.SetCategoryActiveAsync(id, true, r, IfMatch, ct), ct);

    [HttpPost("categories/{id:guid}/deactivate")]
    [RequireIdempotencyKey]
    public Task<ActionResult<StateResult>> DeactivateCategory(Guid id, StateChangeRequest request,
        [FromServices] IValidator<StateChangeRequest> v, CancellationToken ct) =>
        ChangeState(request, v, r => admin.SetCategoryActiveAsync(id, false, r, IfMatch, ct), ct);

    // ---- services ----

    [HttpGet("services")]
    public async Task<ActionResult<AdminServiceList>> Services([FromQuery] Guid? categoryId, [FromQuery] string? status,
        [FromQuery] string? name, CancellationToken ct)
    {
        bool? active = status switch
        {
            null or "" => null,
            "Active" => true,
            "Inactive" => false,
            _ => throw CatalogController.QueryInvalid("status", "INVALID_FORMAT"),
        };
        if (categoryId is { } cid)
        {
            SetETag(await admin.ServicesListETagAsync(cid, ct).ConfigureAwait(false));
        }

        return Ok(await admin.ServicesAsync(categoryId, active, name, ct).ConfigureAwait(false));
    }

    [HttpGet("services/{id:guid}")]
    public async Task<ActionResult<AdminServiceDetail>> Service(Guid id, CancellationToken ct)
    {
        var detail = await admin.ServiceAsync(id, ct).ConfigureAwait(false);
        SetETag(detail.Etag);
        return Ok(detail);
    }

    [HttpPost("services")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminServiceDetail>> CreateService(ServiceInput input, [FromServices] IValidator<ServiceInput> v,
        CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var created = await admin.CreateServiceAsync(input, ct).ConfigureAwait(false);
        SetETag(created.Etag);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("services/{id:guid}")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminServiceDetail>> UpdateService(Guid id, ServiceInput input,
        [FromServices] IValidator<ServiceInput> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var updated = await admin.UpdateServiceAsync(id, input, IfMatch, ct).ConfigureAwait(false);
        SetETag(updated.Etag);
        return Ok(updated);
    }

    [HttpPut("services/order")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminServiceList>> ReorderServices(ServiceReorderRequest request,
        [FromServices] IValidator<ServiceReorderRequest> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var list = await admin.ReorderServicesAsync(request.CategoryId!.Value, request.OrderedIds!, IfMatch, ct).ConfigureAwait(false);
        SetETag(await admin.ServicesListETagAsync(request.CategoryId!.Value, ct).ConfigureAwait(false));
        return Ok(list);
    }

    [HttpPost("services/{id:guid}/activate")]
    [RequireIdempotencyKey]
    public Task<ActionResult<StateResult>> ActivateService(Guid id, StateChangeRequest request,
        [FromServices] IValidator<StateChangeRequest> v, CancellationToken ct) =>
        ChangeState(request, v, r => admin.SetServiceActiveAsync(id, true, r, IfMatch, ct), ct);

    [HttpPost("services/{id:guid}/deactivate")]
    [RequireIdempotencyKey]
    public Task<ActionResult<StateResult>> DeactivateService(Guid id, StateChangeRequest request,
        [FromServices] IValidator<StateChangeRequest> v, CancellationToken ct) =>
        ChangeState(request, v, r => admin.SetServiceActiveAsync(id, false, r, IfMatch, ct), ct);

    private async Task<ActionResult<StateResult>> ChangeState(StateChangeRequest request, IValidator<StateChangeRequest> v,
        Func<Application.Common.ReasonBlock, Task<StateResult>> change, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await change(request.Reason!).ConfigureAwait(false));
    }

    private string? IfMatch => Request.Headers.IfMatch.ToString() is { Length: > 0 } value ? value : null;

    private void SetETag(string etag) => Response.Headers.ETag = "\"" + etag + "\"";
}

/// <summary>Price ranges, fees and commission (API_PAYMENTS_ADMIN_SUPPORT §6). Permission <c>pricing.manage</c>.</summary>
[ApiController]
[ApiVersion(1)]
[Authorize(Policy = AccessPolicies.StaffPrefix + "pricing.manage")]
[Route(ApiRoutes.Prefix + "/admin")]
[Produces("application/json")]
public sealed class AdminPricingController(PricingAdmin pricing) : ControllerBase
{
    [HttpGet("pricing-rules")]
    public async Task<ActionResult<PricingRuleList>> PricingRules([FromQuery] Guid? categoryId, CancellationToken ct) =>
        Ok(await pricing.RulesAsync(categoryId, ct).ConfigureAwait(false));

    [HttpPost("pricing-rules/{serviceId:guid}/preview")]
    public async Task<ActionResult<PricePreview>> Preview(Guid serviceId, PricePreviewRequest request,
        [FromServices] IValidator<PricePreviewRequest> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await pricing.PreviewAsync(serviceId, request, ct).ConfigureAwait(false));
    }

    [HttpPut("pricing-rules/{serviceId:guid}")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<PricingUpdateResult>> UpdatePricing(Guid serviceId, PricingUpdateRequest request,
        [FromServices] IValidator<PricingUpdateRequest> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var result = await pricing.UpdateAsync(serviceId, request, Header("If-Match"), ct).ConfigureAwait(false);
        Response.Headers.ETag = "\"" + result.Etag + "\"";
        return Ok(result);
    }

    [HttpGet("commission-rules")]
    public async Task<ActionResult<CommissionList>> Commission(CancellationToken ct) =>
        Ok(await pricing.CommissionAsync(ct).ConfigureAwait(false));

    [HttpPost("commission-rules")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CommissionChangeResult>> ChangeCommission(CommissionChangeRequest request,
        [FromServices] IValidator<CommissionChangeRequest> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var result = await pricing.ChangeCommissionAsync(request, Header("If-Match"), Header("If-None-Match"), ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpGet("commission-rules/{categoryId:guid}/history")]
    public async Task<ActionResult<CommissionHistory>> CommissionHistory(Guid categoryId, CancellationToken ct) =>
        Ok(await pricing.CommissionHistoryAsync(categoryId, ct).ConfigureAwait(false));

    private string? Header(string name) => Request.Headers[name].ToString() is { Length: > 0 } value ? value : null;
}
