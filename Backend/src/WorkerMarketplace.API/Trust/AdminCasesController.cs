using System.Globalization;
using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.API.Payments;
using WorkerMarketplace.Application.Trust;
using WorkerMarketplace.Application.Trust.Contracts;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.API.Trust;

/// <summary>Admin case pages (§9, AD-09…AD-11): queue, search, detail, evidence, chat, actions and resolution.</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/admin/cases")]
[Produces("application/json")]
public sealed class AdminCasesController(AdminCaseService cases, DisputeResolutionService resolutions) : ControllerBase
{
    private const string View = AccessPolicies.StaffPrefix + "disputes.view";
    private const string Resolve = AccessPolicies.StaffPrefix + "disputes.resolve";
    private const string AssignCases = AccessPolicies.StaffPrefix + "cases.assign";
    private static readonly string[] Tabs = ["unassigned", "open", "escalated", "resolved", "rejected", "all"];
    private static readonly string[] RaisedBy = ["Customer", "Provider", "System"];
    private static readonly string[] Sorts =
    [
        "resolutionDueAtUtc:asc", "resolutionDueAtUtc:desc", "firstResponseDueAtUtc:asc", "firstResponseDueAtUtc:desc",
        "createdAtUtc:asc", "createdAtUtc:desc",
    ];

    [HttpGet]
    [Authorize(Policy = View)]
    public async Task<ActionResult<AdminCaseList>> List(
        [FromQuery] string? tab, [FromQuery] string? type, [FromQuery] string? status, [FromQuery] string? categoryCode,
        [FromQuery] string? raisedBy, [FromQuery] string? assignee, [FromQuery] bool? slaAtRisk, [FromQuery] string? from,
        [FromQuery] string? to, [FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] string? sort,
        CancellationToken ct)
    {
        if (tab is not null && !Tabs.Contains(tab))
        {
            throw QueryErrors.QueryInvalid("tab", "INVALID_VALUE");
        }

        if (raisedBy is not null && !RaisedBy.Contains(raisedBy))
        {
            throw QueryErrors.QueryInvalid("raisedBy", "INVALID_VALUE");
        }

        if (assignee is not null && assignee != "none" && !Guid.TryParse(assignee, out _))
        {
            throw QueryErrors.QueryInvalid("assignee", "INVALID_VALUE");
        }

        if (sort is not null && !Sorts.Contains(sort))
        {
            throw QueryErrors.QueryInvalid("sort", "INVALID_VALUE");
        }

        var filter = new AdminCaseFilter
        {
            Tab = tab ?? "all",
            Type = AdminQuery.Many<CaseType>(type?.Replace('|', ','), "type").Select(t => t.ToString()).ToList(),
            Status = AdminQuery.Many<CaseStatus>(status?.Replace('|', ','), "status").Select(s => s.ToString()).ToList(),
            CategoryCode = categoryCode,
            RaisedBy = raisedBy,
            Assignee = assignee,
            SlaAtRisk = slaAtRisk,
            From = Date(from, "from"),
            To = Date(to, "to"),
            Sort = sort ?? "resolutionDueAtUtc:asc",
            Page = ProviderMoneyController.PageOf(page),
            PageSize = ProviderMoneyController.SizeOf(pageSize),
        };
        if (filter.From is not null && filter.To is not null && filter.To < filter.From)
        {
            throw QueryErrors.QueryInvalid("to", "DATE_RANGE_INVALID");
        }

        return Ok(await cases.ListAsync(filter, ct).ConfigureAwait(false));
    }

    /// <summary>Free-text search; the text travels in the body so it never appears in URLs or request logs.</summary>
    [HttpPost("search")]
    [Authorize(Policy = View)]
    public async Task<ActionResult<AdminCaseList>> Search(CaseSearchRequest request,
        [FromServices] IValidator<CaseSearchRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await cases.SearchAsync(request, ct).ConfigureAwait(false));
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = View)]
    public async Task<ActionResult<AdminCaseDetail>> Detail(Guid id, CancellationToken ct)
    {
        var detail = await cases.DetailAsync(id, StaffViews.Has(User, "disputes.resolve"), StaffViews.Has(User, "cases.assign"), ct)
            .ConfigureAwait(false);
        Response.SetETag(detail.Etag);
        return Ok(detail);
    }

    [HttpGet("{id:guid}/evidence")]
    [Authorize(Policy = View)]
    public async Task<ActionResult<CaseEvidence>> Evidence(Guid id, CancellationToken ct) =>
        Ok(await cases.EvidenceAsync(id, ct).ConfigureAwait(false));

    [HttpGet("{id:guid}/chat")]
    [Authorize(Policy = View)]
    public async Task<ActionResult<CaseChat>> Chat(Guid id, [FromQuery] string? cursor, [FromQuery] int? limit,
        CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await cases.ChatAsync(id, cursor, limit, ct).ConfigureAwait(false));
    }

    [HttpPost("{id:guid}/notes")]
    [Authorize(Policy = View)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CaseNoteAdded>> Note(Guid id, CaseNoteRequest request,
        [FromServices] IValidator<CaseNoteRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, await cases.AddNoteAsync(id, request, ct).ConfigureAwait(false));
    }

    [HttpPost("{id:guid}/request-info")]
    [Authorize(Policy = Resolve)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CaseInfoRequested>> RequestInfo(Guid id, CaseInfoRequest request,
        [FromServices] IValidator<CaseInfoRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await cases.RequestInfoAsync(id, request, ct).ConfigureAwait(false));
    }

    [HttpPost("{id:guid}/start-review")]
    [Authorize(Policy = Resolve)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CaseStatusAnswer>> StartReview(Guid id, CancellationToken ct) =>
        Ok(await cases.StartReviewAsync(id, ct).ConfigureAwait(false));

    [HttpPost("{id:guid}/reject")]
    [Authorize(Policy = Resolve)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CaseRejected>> Reject(Guid id, CaseRejectRequest request,
        [FromServices] IValidator<CaseRejectRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await cases.RejectAsync(id, Request.IfMatch(), request, ct).ConfigureAwait(false));
    }

    [HttpPost("{id:guid}/close")]
    [Authorize(Policy = Resolve)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CaseStatusAnswer>> Close(Guid id, CaseCloseRequest request,
        [FromServices] IValidator<CaseCloseRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await cases.CloseAsync(id, Request.IfMatch(), request, ct).ConfigureAwait(false));
    }

    [HttpPost("{id:guid}/assign")]
    [Authorize(Policy = AssignCases)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CaseAssigned>> Assign(Guid id, CaseAssignRequest request,
        [FromServices] IValidator<CaseAssignRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await cases.AssignAsync(id, request, ct).ConfigureAwait(false));
    }

    /// <summary>Active support agents for the assign picker (AD-09), without needing staff management.</summary>
    [HttpGet("agents")]
    [Authorize(Policy = AssignCases)]
    public async Task<ActionResult<CaseAgentOptions>> Agents(CancellationToken ct) =>
        Ok(await cases.AgentsAsync(ct).ConfigureAwait(false));

    [HttpPost("assign")]
    [Authorize(Policy = AssignCases)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CaseBulkAssigned>> BulkAssign(CaseBulkAssignRequest request,
        [FromServices] IValidator<CaseBulkAssignRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await cases.BulkAssignAsync(request, ct).ConfigureAwait(false));
    }

    [HttpPost("{id:guid}/resolve/preview")]
    [Authorize(Policy = Resolve)]
    public async Task<ActionResult<CaseResolutionPreview>> Preview(Guid id, CaseResolveRequest request,
        [FromServices] IValidator<CaseResolveRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await resolutions.PreviewAsync(id, request, ct).ConfigureAwait(false));
    }

    [HttpPost("{id:guid}/resolve")]
    [Authorize(Policy = Resolve)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CaseResolved>> ResolveCase(Guid id, CaseResolveRequest request,
        [FromServices] IValidator<CaseResolveRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await resolutions.ResolveAsync(id, Request.IfMatch(), request, ct).ConfigureAwait(false));
    }

    internal static DateOnly? Date(string? text, string field) =>
        string.IsNullOrEmpty(text) ? null
        : DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date
        : throw QueryErrors.QueryInvalid(field, "INVALID_FORMAT");
}
