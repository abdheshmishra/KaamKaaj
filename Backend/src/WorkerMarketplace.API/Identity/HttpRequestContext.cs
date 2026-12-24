using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.API.Identity;

/// <summary>IP address and reference ID of the current request, for audit entries.</summary>
internal sealed class HttpRequestContext(IHttpContextAccessor accessor) : IRequestContext
{
    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? CorrelationId =>
        accessor.HttpContext is { } context ? CorrelationIdMiddleware.GetTraceId(context) : null;

    public Guid? AnonymousId =>
        Guid.TryParse(accessor.HttpContext?.Request.Headers["X-Anonymous-Id"].ToString(), out var id) && id != Guid.Empty ? id : null;
}
