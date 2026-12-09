using System.Text;
using System.Text.Json;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Application.Common;

/// <summary>
/// The "where to continue" marker for long lists: the sort value and Id of the last item sent. Lists continue after
/// that item, so new rows never make the next page repeat or skip anything. Opaque to apps (base64 JSON).
/// </summary>
public sealed record ListCursor(DateTime? SortValue, long LastId)
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 100;

    public string Encode() => Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this)));

    /// <summary>Null when no cursor was sent; a cursor that can't be read is a request error.</summary>
    public static ListCursor? Decode(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ListCursor>(Encoding.UTF8.GetString(Convert.FromBase64String(text)))
                   ?? throw InvalidCursor();
        }
        catch (Exception error) when (error is FormatException or JsonException)
        {
            throw InvalidCursor();
        }
    }

    public static int Limit(int? limit) => Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit);

    private static AppException InvalidCursor() => FieldErrors.Invalid("cursor", "INVALID_VALUE");
}
