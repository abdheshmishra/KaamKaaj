using System.Buffers.Binary;
using System.Text;

namespace WorkerMarketplace.Application.Files;

/// <summary>
/// Recognises a file by its first bytes (never by name or the browser's claim) and removes photo metadata — EXIF (incl.
/// GPS location), XMP, IPTC and text chunks — before storage. Image pixels are not touched.
/// </summary>
public static class FileInspector
{
    public const string Jpeg = "image/jpeg";
    public const string Png = "image/png";
    public const string WebP = "image/webp";
    public const string Pdf = "application/pdf";

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>The real type, or null if it isn't one of the allowed kinds.</summary>
    public static string? DetectType(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
        {
            return Jpeg;
        }

        if (bytes.Length >= 8 && bytes[..8].SequenceEqual(PngSignature))
        {
            return Png;
        }

        if (bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8))
        {
            return WebP;
        }

        return bytes.Length >= 5 && bytes[..5].SequenceEqual("%PDF-"u8) ? Pdf : null;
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
    private static byte[] StripJpeg(byte[] bytes)
    {
        using var output = new MemoryStream(bytes.Length);
        output.Write(bytes, 0, 2);
        var position = 2;
        while (position + 1 < bytes.Length)
        {
            if (bytes[position] != 0xFF)
            {
                output.Write(bytes, position, bytes.Length - position); // unexpected layout: keep the rest as it is
                break;
            }

            var marker = bytes[position + 1];
            if (marker == 0xFF)
            {
                position++; // padding byte
                continue;
            }

            if (marker is 0xDA or 0xD9)
            {
                // Image data (or the end): copy everything that follows.
                output.Write(bytes, position, bytes.Length - position);
                break;
            }

            if (marker is (>= 0xD0 and <= 0xD7) or 0x01)
            {
                output.Write(bytes, position, 2);
                position += 2;
                continue;
            }

            if (position + 3 >= bytes.Length)
            {
                output.Write(bytes, position, bytes.Length - position);
                break;
            }

            var segmentEnd = position + 2 + ((bytes[position + 2] << 8) | bytes[position + 3]);
            if (segmentEnd > bytes.Length)
            {
                output.Write(bytes, position, bytes.Length - position);
                break;
            }

            if (marker is not (0xE1 or 0xED))
            {
                output.Write(bytes, position, segmentEnd - position);
            }

            position = segmentEnd;
        }

        return output.ToArray();
    }

    // PNG: drop eXIf and text chunks (tEXt, zTXt, iTXt).
    private static byte[] StripPng(byte[] bytes)
    {
        using var output = new MemoryStream(bytes.Length);
        output.Write(bytes, 0, 8);
        var position = 8;
        while (position + 12 <= bytes.Length)
        {
            var length = (int)BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(position, 4));
            var type = Encoding.ASCII.GetString(bytes, position + 4, 4);
            var end = position + 12 + length;
            if (length < 0 || end > bytes.Length)
            {
                output.Write(bytes, position, bytes.Length - position);
                return output.ToArray();
            }

            if (type is not ("eXIf" or "tEXt" or "zTXt" or "iTXt"))
            {
                output.Write(bytes, position, end - position);
            }

            position = end;
            if (type == "IEND")
            {
                break;
            }
        }

        return output.ToArray();
    }

    // WebP: drop EXIF and XMP chunks, clear their flags in VP8X, fix the RIFF size.
    private static byte[] StripWebP(byte[] bytes)
    {
        using var output = new MemoryStream(bytes.Length);
        output.Write(bytes, 0, 12);
        var position = 12;
        while (position + 8 <= bytes.Length)
        {
            var type = Encoding.ASCII.GetString(bytes, position, 4);
            var size = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(position + 4, 4));
            var end = position + 8 + size + (size % 2);
            if (size < 0 || position + 8 + size > bytes.Length)
            {
                output.Write(bytes, position, bytes.Length - position);
                break;
            }

            end = Math.Min(end, bytes.Length);
            if (type is "EXIF" or "XMP ")
            {
                position = end;
                continue;
            }

            var chunk = bytes.AsSpan(position, end - position).ToArray();
            if (type == "VP8X" && size >= 1)
            {
                chunk[8] &= 0b1111_0011; // clear the EXIF (0x08) and XMP (0x04) flags
            }

            output.Write(chunk);
            position = end;
        }

        var result = output.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4, 4), (uint)(result.Length - 8));
        return result;
    }
}
