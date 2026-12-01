namespace WorkerMarketplace.Application.Abstractions;

/// <summary>Facts about the current request that audit entries record (empty for command-line tasks).</summary>
public interface IRequestContext
{
    string? IpAddress { get; }
    string? CorrelationId { get; }
}
