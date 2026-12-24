namespace WorkerMarketplace.Application.Files;

/// <summary>Private storage for file bytes. Storage keys are never public addresses.</summary>
public interface IFileStorage
{
    Task SaveAsync(string storageKey, byte[] content, CancellationToken cancellationToken);

    /// <summary>Null when the object doesn't exist.</summary>
    Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken);

    /// <summary>
    /// Removes the bytes (data keeping, D-130). The file's row stays, marked deleted. Nothing to remove is not an error.
    /// </summary>
    Task DeleteAsync(string storageKey, CancellationToken cancellationToken);
}
