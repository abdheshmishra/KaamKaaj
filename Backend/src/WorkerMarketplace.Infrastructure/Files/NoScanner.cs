using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Core.Files;

namespace WorkerMarketplace.Infrastructure.Files;

/// <summary>
/// Used when no scanner is configured: files stay Pending and can't be viewed (409 FILE_NOT_READY).
/// This is the safe default.
/// </summary>
internal sealed class NoScanner : IFileScanner
{
    public Task<FileScanStatus> ScanAsync(byte[] content, CancellationToken cancellationToken) =>
        Task.FromResult(FileScanStatus.Pending);
}
