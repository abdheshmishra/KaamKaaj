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

/// <summary>
/// Support agent pages (§16, SP-01, SP-02). Every route is scoped to cases assigned to the caller: anything else is
/// 404. Agents never resolve, refund, cancel, complete or restrict.
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/support/cases")]
[Produces("application/json")]
[Authorize(Policy = AccessPolicies.Support)]
public sealed class SupportCasesController(SupportCaseService support) : ControllerBase
{
    private static readonly string[] Tabs = ["needs-response", "awaiting-information", "recommended", "closed"];
    private static readonly string[] Slas = ["OnTime", "AtRisk", "Overdue"];
    private static readonly string[] Sorts =
    [
        "firstResponseDueAtUtc:asc", "firstResponseDueAtUtc:desc", "resolutionDueAtUtc:asc", "resolutionDueAtUtc:desc",
        "createdAtUtc:asc", "createdAtUtc:desc",
    ];

    [HttpGet]
    public async Task<ActionResult<SupportCaseList>> List([FromQuery] string? tab, [FromQuery] string? type,
        [FromQuery] string? sla, [FromQuery] string? from, [FromQuery] string? to, [FromQuery] int? page,
        [FromQuery] int? pageSize, [FromQuery] string? sort, CancellationToken ct)
    {
        if (tab is not null && !Tabs.Contains(tab))
        {
            throw QueryErrors.QueryInvalid("tab", "INVALID_VALUE");
        }

        if (sla is not null && !Slas.Contains(sla))
        {
            throw QueryErrors.QueryInvalid("sla", "INVALID_VALUE");
        }

        if (sort is not null && !Sorts.Contains(sort))
        {
            throw QueryErrors.QueryInvalid("sort", "INVALID_VALUE");
        }

        var filter = new SupportCaseFilter
        {
            Tab = tab,
            Type = AdminQuery.Many<CaseType>(type?.Replace('|', ','), "type").Select(t => t.ToString()).ToList(),
            Sla = sla,
            From = AdminCasesController.Date(from, "from"),
            To = AdminCasesController.Date(to, "to"),
            Sort = sort ?? "firstResponseDueAtUtc:asc",
            Page = ProviderMoneyController.PageOf(page),
            PageSize = ProviderMoneyController.SizeOf(pageSize),
        };
        if (filter.From is not null && filter.To is not null && filter.To < filter.From)
        {
            throw QueryErrors.QueryInvalid("to", "DATE_RANGE_INVALID");
        }

        return Ok(await support.ListAsync(filter, ct).ConfigureAwait(false));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SupportCaseDetail>> Detail(Guid id, CancellationToken ct) =>
        Ok(await support.DetailAsync(id, StaffViews.Has(User, "bookings.view-limited"), ct).ConfigureAwait(false));

    [HttpGet("{id:guid}/chat")]
    [Authorize(Policy = AccessPolicies.StaffPrefix + "chat.read-for-assigned-case")]
    public async Task<ActionResult<CaseChat>> Chat(Guid id, [FromQuery] string? cursor, [FromQuery] int? limit,
        CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await support.ChatAsync(id, cursor, limit, ct).ConfigureAwait(false));
    }

    [HttpPost("{id:guid}/notes")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CaseNoteAdded>> Note(Guid id, CaseNoteRequest request,
        [FromServices] IValidator<CaseNoteRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, await support.AddNoteAsync(id, request, ct).ConfigureAwait(false));
    }

    [HttpPost("{id:guid}/request-info")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CaseInfoRequested>> RequestInfo(Guid id, CaseInfoRequest request,
        [FromServices] IValidator<CaseInfoRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await support.RequestInfoAsync(id, request, ct).ConfigureAwait(false));
    }

    [HttpPost("{id:guid}/recommend")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CaseRecommended>> Recommend(Guid id, CaseRecommendRequest request,
        [FromServices] IValidator<CaseRecommendRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, await support.RecommendAsync(id, request, ct).ConfigureAwait(false));
    }

    [HttpPost("{id:guid}/escalate")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CaseEscalated>> Escalate(Guid id, CaseEscalateRequest request,
        [FromServices] IValidator<CaseEscalateRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await support.EscalateAsync(id, request, ct).ConfigureAwait(false));
    }
}
