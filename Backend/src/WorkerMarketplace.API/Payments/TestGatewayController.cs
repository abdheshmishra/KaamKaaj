using System.Globalization;
using System.Net;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.Infrastructure.Payments;

namespace WorkerMarketplace.API.Payments;

/// <summary>
/// The test payment company's fake checkout page (Development only, D-104). The tester picks what happens; the
/// browser then goes back to the app, which asks the server to check — like a real payment company. No real money.
/// </summary>
[ApiController]
[ApiVersion(1)]
[AllowAnonymous]
[ApiExplorerSettings(IgnoreApi = true)]
[Route(ApiRoutes.Prefix + "/" + TestPaymentGateway.Route)]
public sealed class TestGatewayController(TestPaymentGateway gateway) : ControllerBase
{
    [HttpGet("checkout/{checkoutId}")]
    public IActionResult Checkout(string checkoutId)
    {
        if (!gateway.Enabled || gateway.Describe(checkoutId) is not { } checkout)
        {
            return NotFound();
        }

        var id = WebUtility.HtmlEncode(checkoutId);
        var amount = checkout.Amount.ToString("N2", CultureInfo.InvariantCulture);
        var buttons = checkout.State == "Pending"
            ? $"""
              <form method="post" action="{id}/pay"><button class="pay">Pay Rs {amount}</button></form>
              <form method="post" action="{id}/fail"><button>Payment fails</button></form>
              <form method="post" action="{id}/cancel"><button>Cancel and go back</button></form>
              <form method="post" action="{id}/pay-less"><button>Pay a different amount (test)</button></form>
              """
            : $"<p>This checkout is finished: {WebUtility.HtmlEncode(checkout.State)}.</p>";
        var html = $$"""
            <!DOCTYPE html>
            <html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
            <title>Test payment</title>
            <style>
              body{font-family:system-ui,sans-serif;background:#f4f6f8;margin:0;display:flex;justify-content:center}
              main{background:#fff;margin:2rem 1rem;padding:1.5rem;border-radius:12px;max-width:380px;width:100%;
                   box-shadow:0 2px 12px rgba(0,0,0,.08)}
              .note{background:#fff4e5;color:#7a4b00;padding:.6rem .8rem;border-radius:8px;font-size:.9rem}
              button{width:100%;padding:.8rem;margin-top:.6rem;border-radius:8px;border:1px solid #c9d1d9;
                     background:#fff;font-size:1rem;cursor:pointer}
              .pay{background:#0b7a5c;color:#fff;border-color:#0b7a5c;font-weight:600}
            </style></head>
            <body><main>
              <h1>Test payment</h1>
              <p class="note">Development only. This is not a real payment company and no money moves.</p>
              <p>Amount due: <strong>Rs {{amount}}</strong></p>
              {{buttons}}
            </main></body></html>
            """;
        return Content(html, "text/html; charset=utf-8");
    }

    [HttpPost("checkout/{checkoutId}/{outcome}")]
    public IActionResult Finish(string checkoutId, string outcome)
    {
        if (!gateway.Enabled)
        {
            return NotFound();
        }

        var next = gateway.Finish(checkoutId, outcome);
        return next is null ? NotFound() : Redirect(next);
    }
}
