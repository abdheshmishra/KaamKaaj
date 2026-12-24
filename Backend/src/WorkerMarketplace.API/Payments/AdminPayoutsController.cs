using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Payments;
using WorkerMarketplace.Application.Payments.Contracts;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.API.Payments;

/// <summary>
/// Staff: weekly payout runs, provider balances and statements, cash commission settlements (§12, D-110).
/// Transfers are made outside the platform and recorded here.
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/admin/payouts")]
[Produces("application/json")]
public sealed class AdminPayoutsController(PayoutService payouts, PayoutReviewService review, ProviderMoneyService money)
    : ControllerBase
{
    private const string View = AccessPolicies.StaffPrefix + "payments.view";
    private const string Manage = AccessPolicies.StaffPrefix + "payouts.manage";

    [HttpGet("runs")]
    [Authorize(Policy = View)]
    public async Task<ActionResult<PayoutRunList>> Runs([FromQuery] string? status, [FromQuery] int? page,
        [FromQuery] int? pageSize, CancellationToken ct) =>
        Ok(await payouts.RunsAsync(AdminQuery.One<PayoutRunStatus>(status, "status"),
            ProviderMoneyController.PageOf(page), ProviderMoneyController.SizeOf(pageSize), ct).ConfigureAwait(false));

    [HttpPost("runs")]
    [Authorize(Policy = Manage)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<PayoutRunCreated>> CreateRun(PayoutRunInput input,
        [FromServices] IValidator<PayoutRunInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, await payouts.CreateRunAsync(input, ct).ConfigureAwait(false));
    }

    [HttpGet("runs/{runId:guid}")]
    [Authorize(Policy = View)]
    public async Task<ActionResult<PayoutRunDetail>> Run(Guid runId, CancellationToken ct)
    {
        var run = await payouts.RunAsync(runId, ct).ConfigureAwait(false);
        Response.SetETag(run.Etag);
        return Ok(run);
    }

    [HttpPost("runs/{runId:guid}/approve")]
    [Authorize(Policy = Manage)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<RunStatusResult>> Approve(Guid runId, ApproveRunInput input,
        [FromServices] IValidator<ApproveRunInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var result = await payouts.ApproveAsync(runId, Request.IfMatch(), input, ct).ConfigureAwait(false);
        Response.SetETag(result.Etag);
        return Ok(result);
    }

    /// <summary>Cancels a draft run so its week can be prepared again (D-123).</summary>
    [HttpPost("runs/{runId:guid}/cancel")]
    [Authorize(Policy = Manage)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<RunStatusResult>> Cancel(Guid runId, LineFailedInput input,
        [FromServices] IValidator<LineFailedInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var result = await payouts.CancelAsync(runId, Request.IfMatch(), input, ct).ConfigureAwait(false);
        Response.SetETag(result.Etag);
        return Ok(result);
    }

    [HttpPost("runs/{runId:guid}/lines/{lineId:guid}/record-transfer")]
    [Authorize(Policy = Manage)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<LineResult>> RecordTransfer(Guid runId, Guid lineId, RecordTransferInput input,
        [FromServices] IValidator<RecordTransferInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var result = await payouts.RecordTransferAsync(runId, lineId, Request.IfMatch(), input, ct).ConfigureAwait(false);
        Response.SetETag(result.Etag);
        return Ok(result);
    }

    [HttpPost("runs/{runId:guid}/lines/{lineId:guid}/mark-failed")]
    [Authorize(Policy = Manage)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<LineResult>> MarkFailed(Guid runId, Guid lineId, LineFailedInput input,
        [FromServices] IValidator<LineFailedInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var result = await payouts.MarkFailedAsync(runId, lineId, Request.IfMatch(), input, ct).ConfigureAwait(false);
        Response.SetETag(result.Etag);
        return Ok(result);
    }

    [HttpPost("runs/{runId:guid}/mark-paid")]
    [Authorize(Policy = Manage)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<RunStatusResult>> Close(Guid runId, CancellationToken ct)
    {
        var result = await payouts.CloseAsync(runId, Request.IfMatch(), ct).ConfigureAwait(false);
        Response.SetETag(result.Etag);
        return Ok(result);
    }

    [HttpGet("balances")]
    [Authorize(Policy = View)]
    public async Task<ActionResult<ProviderBalanceList>> Balances([FromQuery] int? page, [FromQuery] int? pageSize,
        [FromQuery] bool? payable, CancellationToken ct) =>
        Ok(await review.BalancesAsync(ProviderMoneyController.PageOf(page), ProviderMoneyController.SizeOf(pageSize), ct,
            payable == true).ConfigureAwait(false));

    [HttpGet("balances/{providerId:guid}")]
    [Authorize(Policy = View)]
    public async Task<ActionResult<EarningsPage>> Statement(Guid providerId, [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct) =>
        Ok(await money.StatementAsync(providerId, from, to, ProviderMoneyController.PageOf(page),
            ProviderMoneyController.SizeOf(pageSize), RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));

    [HttpGet("settlements")]
    [Authorize(Policy = View)]
    public async Task<ActionResult<SettlementOverview>> Settlements(CancellationToken ct) =>
        Ok(await review.SettlementsAsync(ct).ConfigureAwait(false));

    [HttpPost("settlements")]
    [Authorize(Policy = Manage)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<SettlementRecorded>> RecordSettlement(SettlementInput input,
        [FromServices] IValidator<SettlementInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, await review.RecordSettlementAsync(input, ct).ConfigureAwait(false));
    }
}

/// <summary>Staff: payout accounts waiting for review, accept or reject (§12, FR-PAY-020).</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/admin/payout-accounts")]
[Produces("application/json")]
[Authorize(Policy = AccessPolicies.StaffPrefix + "payouts.manage")]
public sealed class AdminPayoutAccountsController(PayoutReviewService review) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PayoutAccountReviewList>> List([FromQuery] string? status, [FromQuery] int? page,
        [FromQuery] int? pageSize, CancellationToken ct) =>
        Ok(await review.AccountsAsync(AdminQuery.One<PayoutAccountStatus>(status, "status") ?? PayoutAccountStatus.PendingReview,
            ProviderMoneyController.PageOf(page), ProviderMoneyController.SizeOf(pageSize), ct).ConfigureAwait(false));

    [HttpPost("{accountId:guid}/accept")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AccountDecision>> Accept(Guid accountId, AccountDecisionInput input,
        [FromServices] IValidator<AccountDecisionInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await review.AcceptAsync(accountId, Request.IfMatch(), input.Reason!, ct).ConfigureAwait(false));
    }

    [HttpPost("{accountId:guid}/reject")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<AccountDecision>> Reject(Guid accountId, AccountDecisionInput input,
        [FromServices] IValidator<AccountDecisionInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await review.RejectAsync(accountId, Request.IfMatch(), input.Reason!, ct).ConfigureAwait(false));
    }
}
