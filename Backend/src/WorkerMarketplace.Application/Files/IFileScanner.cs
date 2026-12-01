using WorkerMarketplace.Core.Files;

namespace WorkerMarketplace.Application.Files;

/// <summary>Virus scanning. Returns Clean, Rejected, or Pending when no scanner is configured.</summary>
public interface IFileScanner
{
    Task<FileScanStatus> ScanAsync(byte[] content, CancellationToken cancellationToken);
}
