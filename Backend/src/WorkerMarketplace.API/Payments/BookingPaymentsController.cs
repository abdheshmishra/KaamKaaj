using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Payments;
using WorkerMarketplace.Application.Payments.Contracts;

namespace WorkerMarketplace.API.Payments;

/// <summary>
/// Paying for a booking (API_PAYMENTS_ADMIN_SUPPORT §1): what is owed, cash or online, the worker's cash record, the
/// customer's confirmation and receipts. Customers who are restricted may still pay what they owe (FR-AUTH-012).
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/bookings")]
[Produces("application/json")]
public sealed class BookingPaymentsController(BookingPaymentService payments) : ControllerBase
{
    [HttpGet("{bookingId:guid}/payment")]
    [Authorize(Policy = AccessPolicies.Customer)]
    public async Task<ActionResult<BookingPaymentSummary>> Get(Guid bookingId, CancellationToken ct) =>
        Ok(await payments.GetAsync(bookingId, RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));

    [HttpPut("{bookingId:guid}/payment-method")]
    [Authorize(Policy = AccessPolicies.Customer)]
    public async Task<ActionResult<BookingPaymentSummary>> ChangeMethod(Guid bookingId, PaymentMethodInput input,
        [FromServices] IValidator<PaymentMethodInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await payments.ChangeMethodAsync(bookingId, input, RequestLanguage.Of(HttpContext), ct)
            .ConfigureAwait(false));
    }

    /// <summary>The person doing the job records the cash received.</summary>
    [HttpPost("{bookingId:guid}/cash/record")]
    [Authorize(Policy = AccessPolicies.ProviderWorker)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CashRecorded>> RecordCash(Guid bookingId, CashAmountInput input,
        [FromServices] IValidator<CashAmountInput> validator, [FromServices] BookingWorkService work,
        CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await work.RecordCashAsync(bookingId, input, ct).ConfigureAwait(false));
    }

    [HttpPost("{bookingId:guid}/cash/confirm")]
    [Authorize(Policy = AccessPolicies.Customer)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<CashConfirmed>> ConfirmCash(Guid bookingId, CashAmountInput input,
        [FromServices] IValidator<CashAmountInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await payments.ConfirmCashAsync(bookingId, input, ct).ConfigureAwait(false));
    }

    /// <summary>The receipt of a paid item (JSON; the website prints it — no PDF library is approved, D-104).</summary>
    [HttpGet("{bookingId:guid}/receipt")]
    [Authorize(Policy = AccessPolicies.Customer)]
    public async Task<ActionResult<Receipt>> Receipt(Guid bookingId, [FromQuery] Guid? paymentId,
        CancellationToken ct) =>
        Ok(await payments.ReceiptAsync(bookingId, paymentId, RequestLanguage.Of(HttpContext), ct)
            .ConfigureAwait(false));
}
