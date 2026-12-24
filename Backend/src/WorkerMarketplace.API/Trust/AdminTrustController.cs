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

/// <summary>Trust and safety (§10, AD-12): fraud flags.</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/admin/fraud-flags")]
[Produces("application/json")]
public sealed class AdminFraudFlagsController(FraudFlagService flags) : ControllerBase
{
    private const string Manage = AccessPolicies.StaffPrefix + "fraud.manage";
    private static readonly string[] TargetTypes = ["User", "Provider", "Booking"];

    [HttpGet]
    [Authorize(Policy = Manage)]
    public async Task<ActionResult<AdminFlagList>> List([FromQuery] string? status, [FromQuery] string? source,
        [FromQuery] string? flagType, [FromQuery] string? targetType, [FromQuery] string? severity,
        [FromQuery] string? from, [FromQuery] string? to, [FromQuery] int? page, [FromQuery] int? pageSize,
        CancellationToken ct)
    {
        if (targetType is not null && !TargetTypes.Contains(targetType))
        {
            throw QueryErrors.QueryInvalid("targetType", "INVALID_VALUE");
        }

        if (flagType is { Length: > 50 })
        {
            throw QueryErrors.QueryInvalid("flagType", "INVALID_VALUE");
        }

        var filter = new AdminFlagFilter
        {
            Status = AdminQuery.One<FraudFlagStatus>(status, "status")?.ToString(),
            Source = AdminQuery.One<FraudFlagSource>(source, "source")?.ToString(),
            Severity = AdminQuery.One<FraudFlagSeverity>(severity, "severity")?.ToString(),
            FlagType = flagType,
            TargetType = targetType,
            From = AdminCasesController.Date(from, "from"),
            To = AdminCasesController.Date(to, "to"),
            Page = ProviderMoneyController.PageOf(page),
            PageSize = ProviderMoneyController.SizeOf(pageSize),
        };
        if (filter.From is not null && filter.To is not null && filter.To < filter.From)
        {
            throw QueryErrors.QueryInvalid("to", "DATE_RANGE_INVALID");
        }

        return Ok(await flags.ListAsync(filter, ct).ConfigureAwait(false));
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = Manage)]
    public async Task<ActionResult<AdminFlagDetail>> Detail(Guid id, CancellationToken ct)
    {
        var detail = await flags.DetailAsync(id, ct).ConfigureAwait(false);
        Response.SetETag(detail.Etag);
        return Ok(detail);
    }

    [HttpPost]
    [Authorize(Policy = Manage)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminFlagCreated>> Create(AdminFlagCreateRequest request,
        [FromServices] IValidator<AdminFlagCreateRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, await flags.CreateAsync(request, ct).ConfigureAwait(false));
    }

    [HttpPost("{id:guid}/notes")]
    [Authorize(Policy = Manage)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminFlagNoteAdded>> Note(Guid id, AdminFlagNoteRequest request,
        [FromServices] IValidator<AdminFlagNoteRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, await flags.AddNoteAsync(id, request, ct).ConfigureAwait(false));
    }

    [HttpPost("{id:guid}/close")]
    [Authorize(Policy = Manage)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminFlagClosed>> Close(Guid id, AdminFlagCloseRequest request,
        [FromServices] IValidator<AdminFlagCloseRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await flags.CloseAsync(id, Request.IfMatch(), request, ct).ConfigureAwait(false));
    }
}

/// <summary>Review moderation (§10, AD-18).</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/admin/reviews")]
[Produces("application/json")]
public sealed class AdminReviewsController(ReviewModerationService reviews) : ControllerBase
{
    private const string Moderate = AccessPolicies.StaffPrefix + "reviews.moderate";
    private static readonly string[] Statuses = ["Visible", "Hidden"];
    private static readonly string[] ReplyStatuses = ["None", "Visible", "Hidden"];

    [HttpGet]
    [Authorize(Policy = Moderate)]
    public async Task<ActionResult<AdminReviewList>> List([FromQuery] string? status, [FromQuery] string? replyStatus,
        [FromQuery] int? rating, [FromQuery] Guid? providerId, [FromQuery] string? from, [FromQuery] string? to,
        [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct)
    {
        if (status is not null && !Statuses.Contains(status))
        {
            throw QueryErrors.QueryInvalid("status", "INVALID_VALUE");
        }

        if (replyStatus is not null && !ReplyStatuses.Contains(replyStatus))
        {
            throw QueryErrors.QueryInvalid("replyStatus", "INVALID_VALUE");
        }

        if (rating is < 1 or > 5)
        {
            throw QueryErrors.QueryInvalid("rating", "OUT_OF_RANGE");
        }

        var filter = new AdminReviewFilter
        {
            Status = status,
            ReplyStatus = replyStatus,
            Rating = rating,
            ProviderId = providerId,
            From = AdminCasesController.Date(from, "from"),
            To = AdminCasesController.Date(to, "to"),
            Page = ProviderMoneyController.PageOf(page),
            PageSize = ProviderMoneyController.SizeOf(pageSize),
        };
        if (filter.From is not null && filter.To is not null && filter.To < filter.From)
        {
            throw QueryErrors.QueryInvalid("to", "DATE_RANGE_INVALID");
        }

        return Ok(await reviews.ListAsync(filter, ct).ConfigureAwait(false));
    }

    /// <summary>Free-text search; the text travels in the body so it never appears in URLs or request logs.</summary>
    [HttpPost("search")]
    [Authorize(Policy = Moderate)]
    public async Task<ActionResult<AdminReviewList>> Search(AdminReviewSearchRequest request,
        [FromServices] IValidator<AdminReviewSearchRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await reviews.SearchAsync(request, ct).ConfigureAwait(false));
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = Moderate)]
    public async Task<ActionResult<AdminReviewDetail>> Detail(Guid id, CancellationToken ct)
    {
        var detail = await reviews.DetailAsync(id, ct).ConfigureAwait(false);
        Response.SetETag(detail.Etag);
        return Ok(detail);
    }

    [HttpPost("{id:guid}/hide")]
    [Authorize(Policy = Moderate)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminReviewHidden>> Hide(Guid id, AdminReviewActionRequest request,
        [FromServices] IValidator<AdminReviewActionRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await reviews.HideAsync(id, Request.IfMatch(), request, ct).ConfigureAwait(false));
    }

    [HttpPost("{id:guid}/unhide")]
    [Authorize(Policy = Moderate)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminReviewHidden>> Unhide(Guid id, AdminReviewActionRequest request,
        [FromServices] IValidator<AdminReviewActionRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await reviews.UnhideAsync(id, Request.IfMatch(), request, ct).ConfigureAwait(false));
    }

    [HttpPost("{id:guid}/reply/hide")]
    [Authorize(Policy = Moderate)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminReplyHidden>> HideReply(Guid id, AdminReviewActionRequest request,
        [FromServices] IValidator<AdminReviewActionRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await reviews.HideReplyAsync(id, Request.IfMatch(), request, ct).ConfigureAwait(false));
    }

    [HttpPost("{id:guid}/reply/unhide")]
    [Authorize(Policy = Moderate)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AdminReplyHidden>> UnhideReply(Guid id, AdminReviewActionRequest request,
        [FromServices] IValidator<AdminReviewActionRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct).ConfigureAwait(false);
        return Ok(await reviews.UnhideReplyAsync(id, Request.IfMatch(), request, ct).ConfigureAwait(false));
    }
}
