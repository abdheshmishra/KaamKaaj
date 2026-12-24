using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.API.Payments;
using WorkerMarketplace.API.Trust;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Operations.Settings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.API.Operations;

/// <summary>Settings, service areas and reason lists (API §14, AD-15, step 10.5).</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/admin")]
[Produces("application/json")]
public sealed class AdminSettingsController(SettingsService settings, AreasAndReasonsService areas) : ControllerBase
{
    private const string Manage = AccessPolicies.StaffPrefix + "settings.manage";

    [HttpGet("settings")]
    [Authorize(Policy = Manage)]
    public async Task<ActionResult<SettingsView>> Settings(CancellationToken ct) =>
        Ok(await settings.GetAsync(ct).ConfigureAwait(false));

    [HttpPut("settings")]
    [Authorize(Policy = Manage)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<SettingsSaved>> SaveSettings(SettingsSaveRequest request,
        [FromServices] IValidator<SettingsSaveRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var saved = await settings.SaveAsync(Request.IfMatch(), request, ct).ConfigureAwait(false);
        Response.SetETag(saved.Group.Etag);
        return Ok(saved);
    }

    [HttpGet("areas")]
    [Authorize(Policy = Manage)]
    public async Task<ActionResult<AdminAreaList>> Areas([FromQuery] string? parentType, [FromQuery] int? parentId,
        [FromQuery] string? q, CancellationToken ct)
    {
        if (parentType is not null and not ("District" or "Municipality"))
        {
            throw QueryErrors.QueryInvalid("parentType", "INVALID_VALUE");
        }

        if (parentType is not null && parentId is null)
        {
            throw QueryErrors.QueryInvalid("parentId", "REQUIRED");
        }

        if (q is { Length: > 100 })
        {
            throw QueryErrors.QueryInvalid("q", "TOO_LONG");
        }

        return Ok(await areas.AreasAsync(new AdminAreaQuery(parentType, parentId, q), ct).ConfigureAwait(false));
    }

    [HttpPost("areas/disable")]
    [Authorize(Policy = Manage)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AreasDisabled>> DisableAreas(AdminAreaChangeRequest request,
        [FromServices] IValidator<AdminAreaChangeRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await areas.DisableAsync(request, ct).ConfigureAwait(false));
    }

    [HttpPost("areas/enable")]
    [Authorize(Policy = Manage)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AreasEnabled>> EnableAreas(AdminAreaChangeRequest request,
        [FromServices] IValidator<AdminAreaChangeRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await areas.EnableAsync(request, ct).ConfigureAwait(false));
    }

    [HttpGet("reason-codes")]
    [Authorize(Policy = Manage)]
    public async Task<ActionResult<AdminReasonList>> Reasons([FromQuery] string? listCode, [FromQuery] bool? includeInactive,
        CancellationToken ct)
    {
        if (listCode is not null && !ReasonLists.All.Contains(listCode))
        {
            throw QueryErrors.QueryInvalid("listCode", "INVALID_VALUE");
        }

        return Ok(await areas.ReasonsAsync(listCode, includeInactive ?? false, ct).ConfigureAwait(false));
    }

    [HttpPost("reason-codes")]
    [Authorize(Policy = Manage)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminReasonItem>> CreateReason(AdminReasonCreateRequest request,
        [FromServices] IValidator<AdminReasonCreateRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var created = await areas.CreateReasonAsync(request, ct).ConfigureAwait(false);
        Response.SetETag(created.Etag);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("reason-codes/{listCode}/{code}")]
    [Authorize(Policy = Manage)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminReasonItem>> UpdateReason(string listCode, string code, AdminReasonUpdateRequest request,
        [FromServices] IValidator<AdminReasonUpdateRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var updated = await areas.UpdateReasonAsync(listCode, code, Request.IfMatch(), request, ct).ConfigureAwait(false);
        Response.SetETag(updated.Etag);
        return Ok(updated);
    }
}

/// <summary>The admin dashboard (API §4, AD-01) and reports (API §13, AD-13).</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/admin")]
[Produces("application/json")]
public sealed class AdminDashboardController(DashboardService dashboard, ReportService reports, IClock clock) : ControllerBase
{
    [HttpGet("dashboard")]
    [Authorize(Policy = AccessPolicies.StaffPrefix + "dashboard.view")]
    public async Task<ActionResult<DashboardView>> Dashboard([FromQuery] string? from, [FromQuery] string? to,
        CancellationToken ct)
    {
        var (start, end) = ReportRange.Resolve(AdminCasesController.Date(from, "from"), AdminCasesController.Date(to, "to"),
            clock, required: false);
        var access = new DashboardAccess(
            Kyc: StaffViews.Has(User, "kyc.review"),
            Cases: StaffViews.Has(User, "cases.assign"),
            Bookings: StaffViews.Has(User, "bookings.view"),
            Payments: StaffViews.Has(User, "payments.view"),
            Flags: StaffViews.Has(User, "fraud.manage"),
            Users: StaffViews.Has(User, "users.view"));
        return Ok(await dashboard.GetAsync(start, end, access, ct).ConfigureAwait(false));
    }

    /// <summary>A report as JSON, or with <c>format=csv</c> a CSV file (audited as <c>report.export</c>).</summary>
    [HttpGet("reports/{report}")]
    [Authorize(Policy = AccessPolicies.StaffPrefix + "reports.view")]
    [Produces("application/json", "text/csv")]
    public async Task<IActionResult> Report(string report, [FromQuery] string? from, [FromQuery] string? to,
        [FromQuery] Guid? categoryId, [FromQuery] int? wardId, [FromQuery] int? municipalityId,
        [FromQuery] string? providerType, [FromQuery] string? format, CancellationToken ct)
    {
        if (!ReportService.Reports.Contains(report))
        {
            return NotFound();
        }

        if (format is not (null or "json" or "csv"))
        {
            throw QueryErrors.QueryInvalid("format", "INVALID_VALUE");
        }

        var (start, end) = ReportRange.Resolve(AdminCasesController.Date(from, "from"), AdminCasesController.Date(to, "to"),
            clock, required: true);
        int? category = null;
        if (categoryId is { } publicId)
        {
            category = await reports.CategoryIdAsync(publicId, ct).ConfigureAwait(false)
                       ?? throw QueryErrors.QueryInvalid("categoryId", "NOT_FOUND");
        }

        var filter = new ReportFilter(start, end, category, wardId, municipalityId,
            AdminQuery.One<ProviderType>(providerType, "providerType"));
        if (format == "csv")
        {
            var (fileName, content) = await reports.ExportAsync(report, filter, ct).ConfigureAwait(false);
            return File(content, "text/csv; charset=utf-8", fileName);
        }

        return Ok(await reports.RunAsync(report, filter, ct).ConfigureAwait(false));
    }
}

/// <summary>
/// Reason lists for the staff dialogs (restrict, cancel, hide a review, escalate…). Any signed-in staff member can
/// read the active reasons; changing lists stays with <c>settings.manage</c> (D-121).
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/staff")]
[Produces("application/json")]
public sealed class StaffReasonListsController(AreasAndReasonsService areas) : ControllerBase
{
    [HttpGet("reason-lists/{listCode}")]
    [Authorize(Policy = AccessPolicies.AnyStaff)]
    public async Task<ActionResult<StaffReasonList>> Reasons(string listCode, CancellationToken ct)
    {
        if (!ReasonLists.All.Contains(listCode))
        {
            throw QueryErrors.QueryInvalid("listCode", "INVALID_VALUE");
        }

        return Ok(await areas.StaffReasonsAsync(listCode, ct).ConfigureAwait(false));
    }
}
