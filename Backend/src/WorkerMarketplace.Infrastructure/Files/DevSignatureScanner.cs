using System.Text;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Core.Files;

namespace WorkerMarketplace.Infrastructure.Files;

/// <summary>
/// Development stand-in for a virus scanner: rejects files containing the standard EICAR antivirus test string and
/// accepts everything else. A real scanner must replace it before launch.
/// </summary>
internal sealed class DevSignatureScanner : IFileScanner
{
    private static readonly byte[] Eicar =
        Encoding.ASCII.GetBytes(@"X5O!P%@AP[4\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*");

    public Task<FileScanStatus> ScanAsync(byte[] content, CancellationToken cancellationToken)
    {
        var containsTestVirus = content.AsSpan().IndexOf(Eicar) >= 0;
        return Task.FromResult(containsTestVirus ? FileScanStatus.Rejected : FileScanStatus.Clean);
    }
}
