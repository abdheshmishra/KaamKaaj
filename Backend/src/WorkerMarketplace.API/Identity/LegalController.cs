using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.API.Identity;

/// <summary>Terms of service, privacy policy and provider agreement for the help pages (D-130). No sign-in needed.</summary>
[ApiController]
[ApiVersion(1)]
[AllowAnonymous]
[Route(ApiRoutes.Prefix + "/legal")]
[Produces("application/json")]
public sealed class LegalController(LegalTexts texts) : ControllerBase
{
    /// <summary><c>terms</c>, <c>privacy</c> or <c>provider-agreement</c>; the language follows Accept-Language.</summary>
    [HttpGet("{document}")]
    public async Task<ActionResult<LegalTextView>> Get(string document, CancellationToken ct)
    {
        var text = await texts.FindAsync(document, RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false);
        return text is null ? throw AppException.NotFound() : Ok(text);
    }
}
