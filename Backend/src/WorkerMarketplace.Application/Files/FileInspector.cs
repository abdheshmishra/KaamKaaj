using System.Buffers.Binary;
using System.Text;

namespace WorkerMarketplace.Application.Files;

/// <summary>
/// Recognises a file by its first bytes (never by name or the browser's claim) and removes photo metadata — EXIF (incl.
/// GPS location), XMP, IPTC and text chunks — before storage (T-15). Image pixels are not touched.
/// </summary>
public static class FileInspector
{
    public const string Jpeg = "image/jpeg";
    public const string Png = "image/png";
    public const string WebP = "image/webp";
    public const string Pdf = "application/pdf";

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>The real type, or null if it isn't one of the allowed kinds.</summary>
    public static string? DetectType(ReadOnlySpan<byte> b)
    {
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF)
        {
            return Jpeg;
        }

        if (b.Length >= 8 && b[..8].SequenceEqual(PngSignature))
        {
            return Png;
        }

        if (b.Length >= 12 && b[..4].SequenceEqual("RIFF"u8) && b[8..12].SequenceEqual("WEBP"u8))
        {
            return WebP;
        }

        return b.Length >= 5 && b[..5].SequenceEqual("%PDF-"u8) ? Pdf : null;
    }

    public static string Extension(string contentType) => contentType switch
    {
        Jpeg => ".jpg",
        Png => ".png",
        WebP => ".webp",
        _ => ".pdf",
    };

    /// <summary>Returns the file without metadata (PDFs are returned unchanged).</summary>
    public static byte[] StripMetadata(byte[] data, string contentType) => contentType switch
    {
        Jpeg => StripJpeg(data),
        Png => StripPng(data),
        WebP => StripWebP(data),
        _ => data,
    };

    // JPEG: drop APP1 (EXIF/XMP) and APP13 (IPTC/Photoshop) segments before the image data starts.
    private static byte[] StripJpeg(byte[] b)
    {
        using var output = new MemoryStream(b.Length);
        output.Write(b, 0, 2);
        var i = 2;
        while (i + 1 < b.Length)
        {
            if (b[i] != 0xFF)
            {
                output.Write(b, i, b.Length - i); // unexpected layout: keep the rest as it is
                break;
            }

            var marker = b[i + 1];
            if (marker == 0xFF)
            {
                i++; // padding byte
                continue;
            }

            if (marker is 0xDA or 0xD9)
            {
                output.Write(b, i, b.Length - i); // image data (or end): copy everything that follows
                break;
            }

            if (marker is (>= 0xD0 and <= 0xD7) or 0x01)
            {
                output.Write(b, i, 2);
                i += 2;
                continue;
            }

            if (i + 3 >= b.Length)
            {
                output.Write(b, i, b.Length - i);
                break;
            }

            var segmentEnd = i + 2 + ((b[i + 2] << 8) | b[i + 3]);
            if (segmentEnd > b.Length)
            {
                output.Write(b, i, b.Length - i);
                break;
            }

            if (marker is not (0xE1 or 0xED))
            {
                output.Write(b, i, segmentEnd - i);
            }

            i = segmentEnd;
        }

        return output.ToArray();
    }

    // PNG: drop eXIf and text chunks (tEXt, zTXt, iTXt).
    private static byte[] StripPng(byte[] b)
    {
        using var output = new MemoryStream(b.Length);
        output.Write(b, 0, 8);
        var i = 8;
        while (i + 12 <= b.Length)
        {
            var length = (int)BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(i, 4));
            var type = Encoding.ASCII.GetString(b, i + 4, 4);
            var end = i + 12 + length;
            if (length < 0 || end > b.Length)
            {
                output.Write(b, i, b.Length - i);
                return output.ToArray();
            }

            if (type is not ("eXIf" or "tEXt" or "zTXt" or "iTXt"))
            {
                output.Write(b, i, end - i);
            }

            i = end;
            if (type == "IEND")
            {
                break;
            }
        }

        return output.ToArray();
    }

    // WebP: drop EXIF and XMP chunks, clear their flags in VP8X, fix the RIFF size.
    private static byte[] StripWebP(byte[] b)
    {
        using var output = new MemoryStream(b.Length);
        output.Write(b, 0, 12);
        var i = 12;
        while (i + 8 <= b.Length)
        {
            var type = Encoding.ASCII.GetString(b, i, 4);
            var size = (int)BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(i + 4, 4));
            var end = i + 8 + size + (size % 2);
            if (size < 0 || i + 8 + size > b.Length)
            {
                output.Write(b, i, b.Length - i);
                break;
            }

            end = Math.Min(end, b.Length);
            if (type is "EXIF" or "XMP ")
            {
                i = end;
                continue;
            }

            var chunk = b.AsSpan(i, end - i).ToArray();
            if (type == "VP8X" && size >= 1)
            {
                chunk[8] &= 0b1111_0011; // clear the EXIF (0x08) and XMP (0x04) flags
            }

            output.Write(chunk);
            i = end;
        }

        var result = output.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4, 4), (uint)(result.Length - 8));
        return result;
    }
}
