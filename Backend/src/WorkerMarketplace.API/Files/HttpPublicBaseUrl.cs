using WorkerMarketplace.Application.Files;

namespace WorkerMarketplace.API.Files;

/// <summary>
/// Public base address of the API for file links: <c>Api:PublicBaseUrl</c> if set, else the current request's host.
/// </summary>
internal sealed class HttpPublicBaseUrl(IHttpContextAccessor accessor, IConfiguration configuration) : IPublicBaseUrl
{
    public string BaseUrl
    {
        get
        {
            if (configuration["Api:PublicBaseUrl"] is { Length: > 0 } configured)
            {
                return configured;
            }

            return accessor.HttpContext is { } context ? $"{context.Request.Scheme}://{context.Request.Host}" : "";
        }
    }
}
