using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Files;

namespace WorkerMarketplace.Infrastructure.Files;

/// <summary>
/// Private file store on the server's own disk, outside the repository and outside any web folder, so files are
/// reachable only through signed links. A cloud object store can replace it behind <see cref="IFileStorage"/>.
/// </summary>
internal sealed class LocalFileStorage(IOptions<FilesOptions> options) : IFileStorage
{
    private const int ReadBufferSize = 81920;

    private readonly string _root = Path.GetFullPath(options.Value.LocalRoot is { Length: > 0 } configured
        ? configured
        : DefaultRoot());

    public async Task SaveAsync(string storageKey, byte[] content, CancellationToken cancellationToken)
    {
        var path = PathFor(storageKey);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // Write to a temporary file first, so a half-written file is never visible under the real key.
        var temporaryPath = path + ".tmp-" + Guid.NewGuid().ToString("N");
        await File.WriteAllBytesAsync(temporaryPath, content, cancellationToken).ConfigureAwait(false);

        // A key is never reused, so an existing file must not be overwritten.
        File.Move(temporaryPath, path, overwrite: false);
    }

    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        var path = PathFor(storageKey);
        if (!File.Exists(path))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.Read, ReadBufferSize, useAsync: true);
        return Task.FromResult<Stream?>(stream);
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        var path = PathFor(storageKey);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private static string DefaultRoot()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "WorkerMarketplace", "files");
    }

    /// <summary>Keys are made by the server, but never allow one to point outside the root.</summary>
    private string PathFor(string storageKey)
    {
        var relativePath = storageKey.Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(_root, relativePath));
        if (!fullPath.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Storage key points outside the file store.");
        }

        return fullPath;
    }
}
