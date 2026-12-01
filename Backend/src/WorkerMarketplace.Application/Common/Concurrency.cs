using System.Security.Cryptography;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Application.Common;

/// <summary>
/// "Edit only if nobody else changed it" (API_CONTRACT §8). Responses carry an <c>ETag</c> (the row version, base64);
/// edits must send it back in <c>If-Match</c>. Missing → 428 PRECONDITION_REQUIRED; different → 412 PRECONDITION_FAILED.
/// </summary>
public static class Concurrency
{
    public static string ETag(byte[] rowVersion) => Convert.ToBase64String(rowVersion);

    /// <summary>One ETag for a whole ordered list (used by reorder): changes when any item changes.</summary>
    public static string ListETag(IEnumerable<(long Id, byte[] RowVersion)> items)
    {
        var bytes = items.OrderBy(i => i.Id).SelectMany(i => BitConverter.GetBytes(i.Id).Concat(i.RowVersion)).ToArray();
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
        var v = value.Trim();
        if (v.StartsWith("W/", StringComparison.Ordinal))
        {
            v = v[2..];
        }

        return v.Trim('"');
    }
}

/// <summary>Reason block required on sensitive admin actions (API_PAYMENTS_ADMIN_SUPPORT §0): text 10–1,000 characters.</summary>
public sealed record ReasonBlock(string? Code, string? Text);
