namespace WorkerMarketplace.Application.Files;

/// <summary>Private storage for file bytes. Storage keys are never public addresses.</summary>
public interface IFileStorage
{
    Task SaveAsync(string storageKey, byte[] content, CancellationToken cancellationToken);

    /// <summary>Null when the object doesn't exist.</summary>
    Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken);
}
