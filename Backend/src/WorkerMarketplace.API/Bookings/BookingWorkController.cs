using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Quotes.Contracts;

namespace WorkerMarketplace.API.Bookings;

/// <summary>
/// Doing the job: the worker sets off, proves arrival with the customer's code, starts, hands in the work and
/// finishes with the customer's completion code (or the customer confirms in the app). Customers see their codes here.
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/bookings")]
[Produces("application/json")]
public sealed class BookingWorkController(BookingWorkService work) : ControllerBase
{
    [HttpPost("{bookingId:guid}/start-travel")]
    [Authorize(Policy = AccessPolicies.ProviderWorker)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<BookingSummary>> StartTravel(Guid bookingId, CancellationToken ct) =>
        Ok(await work.StartTravelAsync(bookingId, ct).ConfigureAwait(false));

    [HttpPost("{bookingId:guid}/verify-arrival")]
    [Authorize(Policy = AccessPolicies.ProviderWorker)]
    [RequireIdempotencyKey]
    [EnableRateLimiting(RateLimits.BookingCodeChecks)]
    public async Task<ActionResult<BookingSummary>> VerifyArrival(Guid bookingId, BookingCodeInput input,
        [FromServices] IValidator<BookingCodeInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await work.VerifyArrivalAsync(bookingId, input, ct).ConfigureAwait(false));
    }

    /// <summary>An inspection visit begins; the provider then sends the price for the work.</summary>
    [HttpPost("{bookingId:guid}/start-inspection")]
    [Authorize(Policy = AccessPolicies.ProviderWorker)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<BookingSummary>> StartInspection(Guid bookingId, CancellationToken ct) =>
        Ok(await work.StartInspectionAsync(bookingId, ct).ConfigureAwait(false));

    /// <summary>A company member tells the company admin that more work is needed.</summary>
    [HttpPost("{bookingId:guid}/extra-work-flags")]
    [Authorize(Policy = AccessPolicies.CompanyMember)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<ExtraWorkFlagCreated>> FlagExtraWork(Guid bookingId, ExtraWorkFlagRequest input,
        [FromServices] IValidator<ExtraWorkFlagRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var flag = await work.FlagExtraWorkAsync(bookingId, input, ct).ConfigureAwait(false);
        return StatusCode(StatusCodes.Status201Created, flag);
    }

    [HttpPost("{bookingId:guid}/start-work")]
    [Authorize(Policy = AccessPolicies.ProviderWorker)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<BookingSummary>> StartWork(Guid bookingId, CancellationToken ct) =>
        Ok(await work.StartWorkAsync(bookingId, ct).ConfigureAwait(false));

    [HttpPost("{bookingId:guid}/submit-work")]
    [Authorize(Policy = AccessPolicies.ProviderWorker)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<BookingSummary>> SubmitWork(Guid bookingId, SubmitWorkRequest input,
        [FromServices] IValidator<SubmitWorkRequest> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await work.SubmitWorkAsync(bookingId, input, ct).ConfigureAwait(false));
    }

    [HttpPost("{bookingId:guid}/verify-completion")]
    [Authorize(Policy = AccessPolicies.ProviderWorker)]
    [RequireIdempotencyKey]
    [EnableRateLimiting(RateLimits.BookingCodeChecks)]
    public async Task<ActionResult<BookingSummary>> VerifyCompletion(Guid bookingId, BookingCodeInput input,
        [FromServices] IValidator<BookingCodeInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        return Ok(await work.VerifyCompletionAsync(bookingId, input, ct).ConfigureAwait(false));
    }

    [HttpPost("{bookingId:guid}/confirm-completion")]
    [Authorize(Policy = AccessPolicies.Customer)]
    [RequireIdempotencyKey]
    public async Task<ActionResult<BookingSummary>> ConfirmCompletion(Guid bookingId, ConfirmCompletionRequest input,
        CancellationToken ct) =>
        Ok(await work.ConfirmCompletionAsync(bookingId, input, ct).ConfigureAwait(false));

    /// <summary>The customer's arrival or completion code. Never cached.</summary>
    [HttpGet("{bookingId:guid}/otp/{purpose}")]
    [Authorize(Policy = AccessPolicies.Customer)]
    public async Task<ActionResult<BookingCodeView>> ShowCode(Guid bookingId, string purpose, CancellationToken ct)
    {
        var view = await work.ShowCodeAsync(bookingId, purpose, ct).ConfigureAwait(false);
        Response.Headers.CacheControl = "no-store";
        return Ok(view);
    }

    /// <summary>A new code for the customer; the old one stops working.</summary>
    [HttpPost("{bookingId:guid}/otp/{purpose}/regenerate")]
    [Authorize(Policy = AccessPolicies.Customer)]
    [RequireIdempotencyKey]
    [EnableRateLimiting(RateLimits.BookingCodeChecks)]
    public async Task<ActionResult<BookingCodeView>> RegenerateCode(Guid bookingId, string purpose,
        CancellationToken ct)
    {
        var view = await work.RegenerateCodeAsync(bookingId, purpose, ct).ConfigureAwait(false);
        Response.Headers.CacheControl = "no-store";
        return StatusCode(StatusCodes.Status201Created, view);
    }
}
