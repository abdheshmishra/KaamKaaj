using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Catalog;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.API.Providers;

/// <summary>Verification (KYC) queue, decisions and provider labels. Needs the <c>kyc.review</c> permission.</summary>
[ApiController]
[ApiVersion(1)]
[Authorize(Policy = AccessPolicies.StaffPrefix + "kyc.review")]
[Route(ApiRoutes.Prefix + "/admin")]
[Produces("application/json")]
public sealed class AdminKycController(
    KycReviewQueueService queue,
    KycDetailService details,
    KycDecisionService decisions,
    ProviderBadgeService badges) : ProviderControllerBase
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    [HttpGet("kyc-applications")]
    public async Task<ActionResult<KycQueue>> Queue([FromQuery] string? type, [FromQuery] string? status,
        [FromQuery] string? from, [FromQuery] string? to, [FromQuery] bool? rereview, [FromQuery] bool? idChanged,
        [FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] string? sort, CancellationToken ct)
    {
        var query = new KycQueueQuery(
            ParseList<ApplicationType>(type, "type"),
            ParseList<ApplicationStatus>(status, "status"),
            ParseDate(from, "from"),
            ParseDate(to, "to"),
            rereview,
            idChanged,
            page is null or < 1 ? 1 : page.Value,
            ParsePageSize(pageSize),
            ParseNewestFirst(sort));
        return Ok(await queue.QueueAsync(query, ct).ConfigureAwait(false));
    }

    /// <summary>Free-text search; the text travels in the body so it never appears in URLs or request logs.</summary>
    [HttpPost("kyc-applications/search")]
    public async Task<ActionResult<KycQueue>> Search(KycSearchRequest request,
        [FromServices] IValidator<KycSearchRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await queue.SearchAsync(request, ct).ConfigureAwait(false));
    }

    [HttpGet("kyc-applications/{id:guid}")]
    public async Task<ActionResult<KycDetail>> Detail(Guid id, CancellationToken ct)
    {
        var detail = await details.DetailAsync(id, ct).ConfigureAwait(false);
        return OkWithETag(detail, detail.Etag);
    }

    [HttpPost("kyc-applications/{id:guid}/start-review")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<StartReviewResult>> StartReview(Guid id, CancellationToken ct) =>
        Ok(await decisions.StartReviewAsync(id, ct).ConfigureAwait(false));

    [HttpPost("kyc-applications/{id:guid}/checks")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CheckResult>> Check(Guid id, CheckRequest request,
        [FromServices] IValidator<CheckRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var result = await decisions.RecordCheckAsync(id, request, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("kyc-applications/{id:guid}/approve")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<ApproveResult>> Approve(Guid id, ApproveRequest request,
        [FromServices] IValidator<ApproveRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await decisions.ApproveAsync(id, request, IfMatch, ct).ConfigureAwait(false));
    }

    [HttpPost("kyc-applications/{id:guid}/reject")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<DecisionResult>> Reject(Guid id, DecisionRequest request,
        [FromServices] IValidator<DecisionRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await decisions.RejectAsync(id, request, IfMatch, ct).ConfigureAwait(false));
    }

    [HttpPost("kyc-applications/{id:guid}/request-changes")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<DecisionResult>> RequestChanges(Guid id, DecisionRequest request,
        [FromServices] IValidator<DecisionRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await decisions.RequestChangesAsync(id, request, IfMatch, ct).ConfigureAwait(false));
    }

    [HttpPost("providers/{id:guid}/badges")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<BadgeResult>> Badge(Guid id, BadgeRequest request,
        [FromServices] IValidator<BadgeRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        var result = await badges.RecordSkillCheckAsync(id, request, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("providers/{id:guid}/badges/{badgeId:guid}/revoke")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<RevokeBadgeResult>> RevokeBadge(Guid id, Guid badgeId, RevokeBadgeRequest request,
        [FromServices] IValidator<RevokeBadgeRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await badges.RevokeBadgeAsync(id, badgeId, request, ct).ConfigureAwait(false));
    }

    /// <summary>A comma-separated list of enum names (exact case), or null when empty.</summary>
    private static List<T>? ParseList<T>(string? text, string field) where T : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var list = new List<T>();
        foreach (var part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!Enum.TryParse<T>(part, ignoreCase: false, out var value) || !Enum.IsDefined(value))
            {
                throw CatalogController.QueryInvalid(field, "INVALID_FORMAT");
            }

            list.Add(value);
        }

        return list;
    }

    private static int ParsePageSize(int? pageSize)
    {
        if (pageSize is null)
        {
            return DefaultPageSize;
        }

        return pageSize is < 1 or > MaxPageSize
            ? throw CatalogController.QueryInvalid("pageSize", "OUT_OF_RANGE")
            : pageSize.Value;
    }

    /// <summary>Oldest first by default; "submittedAtUtc:desc" puts the newest first.</summary>
    private static bool ParseNewestFirst(string? sort) => sort switch
    {
        null or "" or "submittedAtUtc:asc" => false,
        "submittedAtUtc:desc" => true,
        _ => throw CatalogController.QueryInvalid("sort", "INVALID_FORMAT"),
    };
}
