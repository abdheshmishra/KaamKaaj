using System.Globalization;
using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Catalog;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.API.Providers;

/// <summary>Verification (KYC) queue, decisions and badges (API_PAYMENTS_ADMIN_SUPPORT §5). Permission <c>kyc.review</c>.</summary>
[ApiController]
[ApiVersion(1)]
[Authorize(Policy = AccessPolicies.StaffPrefix + "kyc.review")]
[Route(ApiRoutes.Prefix + "/admin")]
[Produces("application/json")]
public sealed class AdminKycController(KycReview review) : ControllerBase
{
    [HttpGet("kyc-applications")]
    public async Task<ActionResult<KycQueue>> Queue([FromQuery] string? type, [FromQuery] string? status, [FromQuery] string? from,
        [FromQuery] string? to, [FromQuery] bool? rereview, [FromQuery] bool? idChanged, [FromQuery] int? page, [FromQuery] int? pageSize,
        [FromQuery] string? sort, CancellationToken ct)
    {
        var query = new KycQueueQuery(ParseList<ApplicationType>(type, "type"), ParseList<ApplicationStatus>(status, "status"),
            ParseDate(from, "from"), ParseDate(to, "to"), rereview, idChanged, page is null or < 1 ? 1 : page.Value,
            pageSize is null ? 20 : pageSize is < 1 or > 100 ? throw CatalogController.QueryInvalid("pageSize", "OUT_OF_RANGE") : pageSize.Value,
            sort switch
            {
                null or "" or "submittedAtUtc:asc" => false,
                "submittedAtUtc:desc" => true,
                _ => throw CatalogController.QueryInvalid("sort", "INVALID_FORMAT"),
            });
        return Ok(await review.QueueAsync(query, ct).ConfigureAwait(false));
    }

    /// <summary>Free-text search; the text travels in the body so it never appears in URLs or request logs.</summary>
    [HttpPost("kyc-applications/search")]
    public async Task<ActionResult<KycQueue>> Search(KycSearchRequest request, [FromServices] IValidator<KycSearchRequest> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await review.SearchAsync(request, ct).ConfigureAwait(false));
    }

    [HttpGet("kyc-applications/{id:guid}")]
    public async Task<ActionResult<KycDetail>> Detail(Guid id, CancellationToken ct)
    {
        var detail = await review.DetailAsync(id, ct).ConfigureAwait(false);
        Response.Headers.ETag = "\"" + detail.Etag + "\"";
        return Ok(detail);
    }

    [HttpPost("kyc-applications/{id:guid}/start-review")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<StartReviewResult>> StartReview(Guid id, CancellationToken ct) =>
        Ok(await review.StartReviewAsync(id, ct).ConfigureAwait(false));

    [HttpPost("kyc-applications/{id:guid}/checks")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CheckResult>> Check(Guid id, CheckRequest request, [FromServices] IValidator<CheckRequest> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, await review.RecordCheckAsync(id, request, ct).ConfigureAwait(false));
    }

    [HttpPost("kyc-applications/{id:guid}/approve")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<ApproveResult>> Approve(Guid id, ApproveRequest request, [FromServices] IValidator<ApproveRequest> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await review.ApproveAsync(id, request, IfMatch, ct).ConfigureAwait(false));
    }

    [HttpPost("kyc-applications/{id:guid}/reject")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<DecisionResult>> Reject(Guid id, DecisionRequest request, [FromServices] IValidator<DecisionRequest> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await review.RejectAsync(id, request, IfMatch, ct).ConfigureAwait(false));
    }

    [HttpPost("kyc-applications/{id:guid}/request-changes")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<DecisionResult>> RequestChanges(Guid id, DecisionRequest request, [FromServices] IValidator<DecisionRequest> v,
        CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await review.RequestChangesAsync(id, request, IfMatch, ct).ConfigureAwait(false));
    }

    [HttpPost("providers/{id:guid}/badges")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<BadgeResult>> Badge(Guid id, BadgeRequest request, [FromServices] IValidator<BadgeRequest> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, await review.RecordSkillCheckAsync(id, request, ct).ConfigureAwait(false));
    }

    [HttpPost("providers/{id:guid}/badges/{badgeId:guid}/revoke")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<RevokeBadgeResult>> RevokeBadge(Guid id, Guid badgeId, RevokeBadgeRequest request,
        [FromServices] IValidator<RevokeBadgeRequest> v, CancellationToken ct)
    {
        await v.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await review.RevokeBadgeAsync(id, badgeId, request, ct).ConfigureAwait(false));
    }

    private string? IfMatch => Request.Headers.IfMatch.ToString() is { Length: > 0 } value ? value : null;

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

    private static DateOnly? ParseDate(string? text, string field) =>
        string.IsNullOrEmpty(text) ? null
        : DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d
        : throw CatalogController.QueryInvalid(field, "INVALID_FORMAT");
}
