using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.Application.Catalog;
using WorkerMarketplace.Application.Catalog.Contracts;
using WorkerMarketplace.Core.Catalog;

namespace WorkerMarketplace.API.Catalog;

/// <summary>Public catalog: categories, services, service detail and keyword search. No sign-in needed.</summary>
[ApiController]
[ApiVersion(1)]
[AllowAnonymous]
[Route(ApiRoutes.Prefix + "/catalog")]
[Produces("application/json")]
public sealed class CatalogController(PublicCatalogService catalog) : ControllerBase
{
    private const int DefaultSearchLimit = 20;

    [HttpGet("categories")]
    public async Task<ActionResult<CategoryList>> Categories(CancellationToken ct) =>
        Ok(await catalog.CategoriesAsync(RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));

    [HttpGet("categories/{categoryId:guid}/services")]
    public async Task<ActionResult<CategoryServices>> Services(Guid categoryId, [FromQuery] string? bookingMode,
        CancellationToken ct)
    {
        var mode = ParseBookingMode(bookingMode);
        var language = RequestLanguage.Of(HttpContext);
        return Ok(await catalog.ServicesAsync(categoryId, mode, language, ct).ConfigureAwait(false));
    }

    [HttpGet("services/{serviceId:guid}")]
    public async Task<ActionResult<ServiceDetail>> Service(Guid serviceId, CancellationToken ct) =>
        Ok(await catalog.ServiceAsync(serviceId, RequestLanguage.Of(HttpContext), ct).ConfigureAwait(false));

    [HttpGet("search")]
    public async Task<ActionResult<CatalogSearchResult>> Search([FromQuery] string? q, [FromQuery] int? limit,
        CancellationToken ct)
    {
        var text = q?.Trim() ?? "";
        if (text.Length < 2)
        {
            throw QueryErrors.QueryInvalid("q", "MIN_LENGTH");
        }

        if (text.Length > 100)
        {
            throw QueryErrors.QueryInvalid("q", "MAX_LENGTH");
        }

        if (limit is < 1 or > 50)
        {
            throw QueryErrors.QueryInvalid("limit", "OUT_OF_RANGE");
        }

        var language = RequestLanguage.Of(HttpContext);
        return Ok(await catalog.SearchAsync(text, limit ?? DefaultSearchLimit, language, ct).ConfigureAwait(false));
    }

    /// <summary>Quotation or FixedPrice; "Both" is not a filter. Empty means no filter.</summary>
    private static BookingMode? ParseBookingMode(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        if (!Enum.TryParse<BookingMode>(value, ignoreCase: false, out var parsed) || parsed == BookingMode.Both)
        {
            throw QueryErrors.QueryInvalid("bookingMode", "INVALID_FORMAT");
        }

        return parsed;
    }
}
