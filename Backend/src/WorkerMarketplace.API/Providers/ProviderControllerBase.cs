using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using WorkerMarketplace.API.Catalog;

namespace WorkerMarketplace.API.Providers;

/// <summary>Request and response helpers shared by the provider controllers.</summary>
public abstract class ProviderControllerBase : ControllerBase
{
    /// <summary>The If-Match header (the ETag from the client's last read), or null when it was not sent.</summary>
    protected string? IfMatch => Request.Headers.IfMatch.ToString() is { Length: > 0 } value ? value : null;

    /// <summary>200 OK with the body, and its version in the ETag header.</summary>
    protected ActionResult<T> OkWithETag<T>(T value, string etag)
    {
        SetETag(etag);
        return Ok(value);
    }

    protected void SetETag(string etag) => Response.Headers.ETag = "\"" + etag + "\"";

    /// <summary>A "yyyy-MM-dd" query value; empty means not given, anything else is a query error.</summary>
    protected static DateOnly? ParseDate(string? text, string field)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        return DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw CatalogController.QueryInvalid(field, "INVALID_FORMAT");
    }
}
