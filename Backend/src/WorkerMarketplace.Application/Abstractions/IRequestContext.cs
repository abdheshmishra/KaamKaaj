namespace WorkerMarketplace.Application.Abstractions;

/// <summary>Facts about the current request that audit entries record (empty for command-line tasks).</summary>
public interface IRequestContext
{
    string? IpAddress { get; }
    string? CorrelationId { get; }

    /// <summary>The app-made visitor id (<c>X-Anonymous-Id</c>, T-11) for logged-out product events; never linked to a person.</summary>
    Guid? AnonymousId => null;
}
