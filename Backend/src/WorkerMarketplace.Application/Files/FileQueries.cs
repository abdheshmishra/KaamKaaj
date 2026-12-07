using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Files;

namespace WorkerMarketplace.Application.Files;

/// <summary>File reads shared by every module that shows a photo or logo.</summary>
internal static class FileQueries
{
    /// <summary>A photo or logo file, only once it has passed the virus scan.</summary>
    public static async Task<StoredFile?> FindCleanFileAsync(this IAppDbContext db, long? fileId,
        CancellationToken ct)
    {
        if (fileId is not { } id)
        {
            return null;
        }

        return await db.Set<StoredFile>().AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == id && f.ScanStatus == FileScanStatus.Clean, ct).ConfigureAwait(false);
    }
}
