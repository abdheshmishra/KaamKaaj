using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Payments;
using WorkerMarketplace.Application.Payments.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Payments;

namespace WorkerMarketplace.API.Payments;

/// <summary>Staff: refunds — list, detail, approve (online), decline, record a manual transfer (§9, D-109).</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/admin/refunds")]
[Produces("application/json")]
public sealed class AdminRefundsController(RefundService refunds) : ControllerBase
{
    private const string View = AccessPolicies.StaffPrefix + "payments.view";
    private const string Approve = AccessPolicies.StaffPrefix + "refunds.approve";

    [HttpGet]
    [Authorize(Policy = View)]
    public async Task<ActionResult<RefundList>> List([FromQuery] string? status, [FromQuery] string? faultParty,
        [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct) =>
        Ok(await refunds.ListAsync(AdminQuery.One<RefundStatus>(status, "status"),
            AdminQuery.One<FaultParty>(faultParty, "faultParty"), ProviderMoneyController.PageOf(page),
            ProviderMoneyController.SizeOf(pageSize), ct).ConfigureAwait(false));

    [HttpGet("{refundId:guid}")]
    [Authorize(Policy = View)]
    public async Task<ActionResult<RefundDetail>> Detail(Guid refundId, CancellationToken ct)
    {
        var detail = await refunds.DetailAsync(refundId, ct).ConfigureAwait(false);
        Response.SetETag(detail.Etag);
        return Ok(detail);
    }

    [HttpPost("{refundId:guid}/approve")]
    [Authorize(Policy = Approve)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<RefundResult>> ApproveRefund(Guid refundId, RefundDecisionInput input,
        [FromServices] IValidator<RefundDecisionInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Done(await refunds.ApproveAsync(refundId, Request.IfMatch(), input.Reason!, ct).ConfigureAwait(false));
    }

    [HttpPost("{refundId:guid}/decline")]
    [Authorize(Policy = Approve)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<RefundResult>> Decline(Guid refundId, RefundDecisionInput input,
        [FromServices] IValidator<RefundDecisionInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Done(await refunds.DeclineAsync(refundId, Request.IfMatch(), input.Reason!, ct).ConfigureAwait(false));
    }

    [HttpPost("{refundId:guid}/record-manual")]
    [Authorize(Policy = Approve)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<RefundResult>> RecordManual(Guid refundId, ManualRefundInput input,
        [FromServices] IValidator<ManualRefundInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Done(await refunds.RecordManualAsync(refundId, Request.IfMatch(), input, ct).ConfigureAwait(false));
    }

    private OkObjectResult Done(RefundResult result)
    {
        Response.SetETag(result.Etag);
        return Ok(result);
    }
}

/// <summary>Staff: payments — list, search, detail; resolving a payment exception or cash mismatch (§11, D-109).</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/admin/payments")]
[Produces("application/json")]
public sealed class AdminPaymentsController(AdminPaymentService payments, ReconciliationService reconciliation)
    : ControllerBase
{
    private const string View = AccessPolicies.StaffPrefix + "payments.view";
    private const string Reconcile = AccessPolicies.StaffPrefix + "payments.reconcile";

    [HttpGet]
    [Authorize(Policy = View)]
    public async Task<ActionResult<AdminPaymentList>> List([FromQuery] string? status, [FromQuery] string? method,
        [FromQuery] string? purpose, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct) =>
        Ok(await payments.ListAsync(AdminQuery.Many<PaymentStatus>(status, "status"),
            AdminQuery.One<PaymentMethod>(method, "method"), AdminQuery.One<PaymentPurpose>(purpose, "purpose"), null,
            ProviderMoneyController.PageOf(page), ProviderMoneyController.SizeOf(pageSize), ct).ConfigureAwait(false));

    [HttpPost("search")]
    [Authorize(Policy = View)]
    public async Task<ActionResult<AdminPaymentList>> Search(PaymentSearchInput input,
        [FromServices] IValidator<PaymentSearchInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var statuses = (input.Filters?.Status ?? []).Select(Enum.Parse<PaymentStatus>).ToList();
        return Ok(await payments.ListAsync(statuses, null, null, input.Q, ProviderMoneyController.PageOf(input.Page),
            ProviderMoneyController.SizeOf(input.PageSize), ct).ConfigureAwait(false));
    }

    [HttpGet("{paymentId:guid}")]
    [Authorize(Policy = View)]
    public async Task<ActionResult<AdminPaymentDetail>> Detail(Guid paymentId, CancellationToken ct) =>
        Ok(await payments.DetailAsync(paymentId, ct).ConfigureAwait(false));

    [HttpPost("reconciliation/{exceptionId:guid}/resolve")]
    [Authorize(Policy = Reconcile)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<ExceptionResolved>> Resolve(Guid exceptionId, ResolveExceptionInput input,
        [FromServices] IValidator<ResolveExceptionInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await payments.ResolveAsync(exceptionId, Request.IfMatch(), input, ct).ConfigureAwait(false));
    }

    /// <summary>Reconciliation exceptions (online differences and cash mismatches) with the day's run summary.</summary>
    [HttpGet("reconciliation")]
    [Authorize(Policy = View)]
    public async Task<ActionResult<ReconciliationList>> Reconciliation([FromQuery] DateOnly? date,
        [FromQuery] string? status, [FromQuery] string? type, [FromQuery] int? page, [FromQuery] int? pageSize,
        CancellationToken ct) =>
        Ok(await reconciliation.ListAsync(date, AdminQuery.Many<ReconciliationStatus>(status, "status"),
            AdminQuery.Many<ReconciliationExceptionType>(type, "type"), ProviderMoneyController.PageOf(page),
            ProviderMoneyController.SizeOf(pageSize), ct).ConfigureAwait(false));

    /// <summary>Compare a day again now (for example when the company's report came late). Adds nothing twice.</summary>
    [HttpPost("reconciliation/run")]
    [Authorize(Policy = Reconcile)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<ReconciliationRunSummary>> RunReconciliation(ReconciliationRunInput input,
        [FromServices] IValidator<ReconciliationRunInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await reconciliation.RunAsync(input.Date!.Value, ct).ConfigureAwait(false));
    }
}

internal static class AdminQuery
{
    internal static T? One<T>(string? value, string field) where T : struct, Enum =>
        string.IsNullOrWhiteSpace(value) ? null
        : Enum.TryParse<T>(value, ignoreCase: false, out var parsed) && Enum.IsDefined(parsed) ? parsed
        : throw QueryErrors.QueryInvalid(field, "INVALID_VALUE");

    internal static IReadOnlyList<T> Many<T>(string? value, string field) where T : struct, Enum =>
        string.IsNullOrWhiteSpace(value)
            ? []
            : value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(v => One<T>(v, field)!.Value).ToList();
}
