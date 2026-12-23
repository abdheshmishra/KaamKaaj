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
/// Individual workers and company admins: earnings, payouts and the payout account (API_PAYMENTS_ADMIN_SUPPORT §3).
/// Company members get 403 (D-016).
/// </summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/provider")]
[Produces("application/json")]
[Authorize(Policy = AccessPolicies.Provider)]
public sealed class ProviderMoneyController(ProviderMoneyService money, PayoutAccountService payoutAccounts)
    : ControllerBase
{
    internal const int DefaultPageSize = 20;
    internal const int MaxPageSize = 100;

    [HttpGet("earnings")]
    public async Task<ActionResult<EarningsPage>> Earnings([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct) =>
        Ok(await money.EarningsAsync(from, to, PageOf(page), SizeOf(pageSize), RequestLanguage.Of(HttpContext), ct)
            .ConfigureAwait(false));

    [HttpGet("earnings/summary")]
    public async Task<ActionResult<EarningsSummary>> Summary([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        CancellationToken ct) =>
        Ok(await money.SummaryAsync(from, to, ct).ConfigureAwait(false));

    [HttpGet("payouts")]
    public async Task<ActionResult<PayoutList>> Payouts([FromQuery] int? page, [FromQuery] int? pageSize,
        CancellationToken ct) =>
        Ok(await money.PayoutsAsync(PageOf(page), SizeOf(pageSize), ct).ConfigureAwait(false));

    [HttpGet("payouts/{payoutId:guid}")]
    public async Task<ActionResult<PayoutDetail>> Payout(Guid payoutId, CancellationToken ct) =>
        Ok(await money.PayoutAsync(payoutId, ct).ConfigureAwait(false));

    [HttpGet("payout-account")]
    public async Task<ActionResult<PayoutAccountView>> PayoutAccount(CancellationToken ct)
    {
        var view = await payoutAccounts.GetAsync(ct).ConfigureAwait(false);
        if (view.Etag is { } etag)
        {
            Response.SetETag(etag);
        }

        return Ok(view);
    }

    /// <summary>Adds or replaces the payout account; it is reviewed before the first payout to it.</summary>
    [HttpPut("payout-account")]
    [RequireIdempotencyKey]
    public async Task<ActionResult<PayoutAccountSaved>> SavePayoutAccount(PayoutAccountInput input,
        [FromServices] IValidator<PayoutAccountInput> validator, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(input, ct).ConfigureAwait(false);
        var saved = await payoutAccounts.SaveAsync(input, Request.IfMatch(), Request.HeaderOrNull("If-None-Match"),
            RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false);
        if (saved.Etag is { } etag)
        {
            Response.SetETag(etag);
        }

        return Ok(saved);
    }

    internal static int PageOf(int? page) => page is null or < 1 ? 1 : page.Value;

    internal static int SizeOf(int? pageSize) =>
        pageSize is null ? DefaultPageSize : Math.Clamp(pageSize.Value, 1, MaxPageSize);
}

/// <summary>Company admins: earnings per booking with the member who did it, and simple reports (CO-07).</summary>
[ApiController]
[ApiVersion(1)]
[Route(ApiRoutes.Prefix + "/company")]
[Produces("application/json")]
[Authorize(Policy = AccessPolicies.CompanyAdmin)]
public sealed class CompanyMoneyController(ProviderMoneyService money) : ControllerBase
{
    [HttpGet("earnings")]
    public async Task<ActionResult<EarningsPage>> Earnings([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] Guid? memberId, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct) =>
        Ok(await money.CompanyEarningsAsync(from, to, memberId, ProviderMoneyController.PageOf(page),
            ProviderMoneyController.SizeOf(pageSize), RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));

    [HttpGet("reports")]
    public async Task<ActionResult<CompanyReport>> Reports([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        CancellationToken ct) =>
        Ok(await money.CompanyReportAsync(from, to, ct).ConfigureAwait(false));
}
