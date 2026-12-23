using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Payments;
using WorkerMarketplace.Application.Payments.Contracts;

namespace WorkerMarketplace.API.Payments;

/// <summary>
/// Paying online: open the payment company's checkout, check the result with the company, and receive its signed
/// callbacks. Paid only after the company's own check (FR-PAY-003).
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/payments")]
[Produces("application/json")]
public sealed class OnlinePaymentsController(OnlinePaymentService online) : ControllerBase
{
    /// <summary>The header carrying a callback's signature.</summary>
    public const string SignatureHeader = "X-Signature";

    [HttpPost("initiate")]
    [Authorize(Policy = AccessPolicies.Customer)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<OnlineCheckout>> Initiate(InitiatePaymentInput input,
        [FromServices] IValidator<InitiatePaymentInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var checkout = await online.InitiateAsync(input, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, checkout);
    }

    [HttpPost("{paymentId:guid}/verify")]
    [Authorize(Policy = AccessPolicies.Customer)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<PaymentVerification>> Verify(Guid paymentId, VerifyPaymentInput input,
        [FromServices] IValidator<VerifyPaymentInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await online.VerifyAsync(paymentId, input, ct).ConfigureAwait(false));
    }

    /// <summary>
    /// The payment company's callback (server to server). Answered 200 also for repeats and unknown checkouts, so the
    /// company stops sending; 401 only for a wrong signature.
    /// </summary>
    [HttpPost("webhook/{provider}")]
    [AllowAnonymous]
    public async Task<IActionResult> Webhook(string provider, CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body);
        var body = await reader.ReadToEndAsync(ct).ConfigureAwait(false);
        await online.ReceiveCallbackAsync(provider, body, Request.Headers[SignatureHeader].FirstOrDefault(), ct)
            .ConfigureAwait(false);
        return Ok(new { received = true });
    }
}
