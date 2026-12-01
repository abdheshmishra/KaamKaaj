using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Infrastructure.Services;

/// <summary>Default outside web requests (e.g. the first-admin setup command): no IP, no correlation ID.</summary>
internal sealed class NoRequestContext : IRequestContext
{
    public string? IpAddress => null;
    public string? CorrelationId => null;
}
