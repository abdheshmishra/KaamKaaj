using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Application.Common;

/// <summary>
/// "Edit only if nobody else changed it". Responses carry an <c>ETag</c> (the row version, base64); edits must send it
/// back in <c>If-Match</c>. Missing → 428 PRECONDITION_REQUIRED; different → 412 PRECONDITION_FAILED.
/// </summary>
public static class Concurrency
{
    public static string ETag(byte[] rowVersion) => Convert.ToBase64String(rowVersion);

    /// <summary>One ETag for a whole ordered list (used by reorder): changes when any item changes.</summary>
    public static string ListETag(IEnumerable<(long Id, byte[] RowVersion)> items)
    {
        var bytes = items
            .OrderBy(item => item.Id)
            .SelectMany(item => BitConverter.GetBytes(item.Id).Concat(item.RowVersion))
            .ToArray();
        return "L" + Convert.ToBase64String(SHA256.HashData(bytes)[..12]);
    }

    /// <summary>Checks the client's If-Match value against the current ETag.</summary>
    public static void Require(string? ifMatch, string currentETag)
    {
        if (string.IsNullOrWhiteSpace(ifMatch))
        {
            throw new AppException(ErrorKind.PreconditionRequired, ErrorCodes.PreconditionRequired,
                "This change needs the If-Match header from your last read.");
        }

        if (!string.Equals(Normalise(ifMatch), currentETag, StringComparison.Ordinal))
        {
            throw Changed();
        }
    }

    public static AppException Changed() =>
        new(ErrorKind.PreconditionFailed, ErrorCodes.PreconditionFailed,
            "Someone else changed this in the meantime. Reload and try again.");

    /// <summary>Accepts <c>"abc"</c>, <c>W/"abc"</c> or <c>abc</c>.</summary>
    public static string Normalise(string value)
    {
        var trimmed = value.Trim();
        if (trimmed.StartsWith("W/", StringComparison.Ordinal))
        {
            trimmed = trimmed[2..];
        }

        return trimmed.Trim('"');
    }

    /// <summary>
    /// Saves the changes. If someone saved the same row between our ETag check and this save, the answer is 412.
    /// </summary>
    public static async Task SaveChangesOrFailIfChangedAsync(this IAppDbContext db, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        try
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Changed();
        }
    }
}
