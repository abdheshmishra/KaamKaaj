using System.Text;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Core.Files;

namespace WorkerMarketplace.Infrastructure.Files;

/// <summary>
/// Private file store on the server's own disk (D-046), outside the repository and outside any web folder, so files are
/// reachable only through signed links. A cloud object store can replace it behind <see cref="IFileStorage"/>.
/// </summary>
internal sealed class LocalFileStorage(IOptions<FilesOptions> options) : IFileStorage
{
    private readonly string _root = Path.GetFullPath(options.Value.LocalRoot is { Length: > 0 } configured
        ? configured
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WorkerMarketplace", "files"));

    public async Task SaveAsync(string storageKey, byte[] content, CancellationToken cancellationToken)
    {
        var path = PathFor(storageKey);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp-" + Guid.NewGuid().ToString("N");
        await File.WriteAllBytesAsync(temp, content, cancellationToken).ConfigureAwait(false);
        File.Move(temp, path, overwrite: false); // a key is never reused
    }

    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        var path = PathFor(storageKey);
        return Task.FromResult<Stream?>(File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true)
            : null);
    }

    /// <summary>Keys are made by the server, but never allow one to point outside the root.</summary>
    private string PathFor(string storageKey)
    {
        var full = Path.GetFullPath(Path.Combine(_root, storageKey.Replace('/', Path.DirectorySeparatorChar)));
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Storage key points outside the file store.");
        }

        return full;
    }
}

/// <summary>
/// Development stand-in for a virus scanner (D-046): rejects files containing the standard EICAR antivirus test string,
/// accepts everything else. A real scanner must replace it before launch (KI-012).
/// </summary>
internal sealed class DevSignatureScanner : IFileScanner
{
    private static readonly byte[] Eicar =
        Encoding.ASCII.GetBytes(@"X5O!P%@AP[4\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*");

    public Task<FileScanStatus> ScanAsync(byte[] content, CancellationToken cancellationToken) =>
        Task.FromResult(content.AsSpan().IndexOf(Eicar) >= 0 ? FileScanStatus.Rejected : FileScanStatus.Clean);
}

/// <summary>No scanner configured: files stay Pending and can't be viewed (409 FILE_NOT_READY) — the safe default.</summary>
internal sealed class NoScanner : IFileScanner
{
    public Task<FileScanStatus> ScanAsync(byte[] content, CancellationToken cancellationToken) =>
        Task.FromResult(FileScanStatus.Pending);
}
