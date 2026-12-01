using System.Buffers.Binary;
using System.Text;

namespace WorkerMarketplace.Tests.Files;

/// <summary>Small hand-made files with known metadata, for checking type detection and metadata removal.</summary>
internal static class TestImages
{
    public const string Gps = "GPSLAT27.7172N85.3240E";

    /// <summary>The standard EICAR antivirus test string: harmless, but every scanner reports it as infected.</summary>
    private const string EicarTestString = @"X5O!P%@AP[4\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*";

    /// <summary>JPEG: APP0 (JFIF, kept), APP1 (EXIF with GPS, removed), DQT (kept), image data.</summary>
    public static byte[] JpegWithGps()
    {
        var exif = Encoding.ASCII.GetBytes("Exif\0\0" + Gps);
        var bytes = new List<byte> { 0xFF, 0xD8 };
        bytes.AddRange([0xFF, 0xE0, 0x00, 0x10, .. "JFIF\0"u8.ToArray(), 1, 1, 0, 0, 1, 0, 1, 0, 0]);
        bytes.AddRange([0xFF, 0xE1, (byte)((exif.Length + 2) >> 8), (byte)((exif.Length + 2) & 0xFF), .. exif]);
        bytes.AddRange([0xFF, 0xDB, 0x00, 0x04, 0x00, 0x00]);
        bytes.AddRange([0xFF, 0xDA, 0x00, 0x02, .. "IMAGEDATA"u8.ToArray(), 0xFF, 0xD9]);
        return [.. bytes];
    }

    public static byte[] JpegOfSize(int size)
    {
        var bytes = new byte[size];
        JpegWithGps().CopyTo(bytes, 0);
        return bytes;
    }

    /// <summary>PNG: IHDR (kept), eXIf with GPS + tEXt (removed), IDAT, IEND.</summary>
    public static byte[] PngWithMetadata()
    {
        var bytes = new List<byte> { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        void Chunk(string type, byte[] data)
        {
            var length = new byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(length, (uint)data.Length);
            bytes.AddRange(length);
            bytes.AddRange(Encoding.ASCII.GetBytes(type));
            bytes.AddRange(data);
            bytes.AddRange([0, 0, 0, 0]); // CRC (not checked by the stripper)
        }

        Chunk("IHDR", new byte[13]);
        Chunk("eXIf", Encoding.ASCII.GetBytes(Gps));
        Chunk("tEXt", Encoding.ASCII.GetBytes("Author\0Someone"));
        Chunk("IDAT", Encoding.ASCII.GetBytes("PIXELS"));
        Chunk("IEND", []);
        return [.. bytes];
    }

    /// <summary>WebP: VP8X with EXIF flag set, VP8 image, EXIF chunk with GPS (removed, flag cleared).</summary>
    public static byte[] WebPWithExif()
    {
        var chunks = new List<byte>();
        void Chunk(string type, byte[] data)
        {
            var size = new byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(size, (uint)data.Length);
            chunks.AddRange(Encoding.ASCII.GetBytes(type));
            chunks.AddRange(size);
            chunks.AddRange(data);
            if (data.Length % 2 == 1)
            {
                chunks.Add(0);
            }
        }

        var vp8x = new byte[10];
        vp8x[0] = 0x08; // EXIF present
        Chunk("VP8X", vp8x);
        Chunk("VP8 ", Encoding.ASCII.GetBytes("IMAGEDATA!"));
        Chunk("EXIF", Encoding.ASCII.GetBytes(Gps));
        var header = new byte[12];
        "RIFF"u8.CopyTo(header);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(4), (uint)(chunks.Count + 4));
        "WEBP"u8.CopyTo(header.AsSpan(8));
        return [.. header, .. chunks];
    }

    public static byte[] Pdf() => Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj << >> endobj\n%%EOF\n");

    /// <summary>A Windows program renamed to .jpg.</summary>
    public static byte[] Executable() => [(byte)'M', (byte)'Z', 0x90, 0x00, 0x03, 0x00, 0x00, 0x00];

    /// <summary>A JPEG that carries the standard EICAR antivirus test string.</summary>
    public static byte[] JpegWithEicar() => [.. JpegWithGps(), .. Encoding.ASCII.GetBytes(EicarTestString)];

    public static bool Contains(byte[] haystack, string text) =>
        haystack.AsSpan().IndexOf(Encoding.ASCII.GetBytes(text)) >= 0;
}
