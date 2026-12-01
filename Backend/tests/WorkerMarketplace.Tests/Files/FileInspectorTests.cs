using System.Buffers.Binary;
using WorkerMarketplace.Application.Files;

namespace WorkerMarketplace.Tests.Files;

/// <summary>Type detection by content and photo-metadata removal. No database needed.</summary>
public sealed class FileInspectorTests
{
    [Fact]
    public void Types_are_recognised_by_content()
    {
        Assert.Equal(FileInspector.Jpeg, FileInspector.DetectType(TestImages.JpegWithGps()));
        Assert.Equal(FileInspector.Png, FileInspector.DetectType(TestImages.PngWithMetadata()));
        Assert.Equal(FileInspector.WebP, FileInspector.DetectType(TestImages.WebPWithExif()));
        Assert.Equal(FileInspector.Pdf, FileInspector.DetectType(TestImages.Pdf()));
        Assert.Null(FileInspector.DetectType(TestImages.Executable()));
        Assert.Null(FileInspector.DetectType("<svg onload=alert(1)>"u8));
    }

    [Fact]
    public void Jpeg_loses_EXIF_but_keeps_image_data()
    {
        var original = TestImages.JpegWithGps();

        var stripped = FileInspector.StripMetadata(original, FileInspector.Jpeg);

        Assert.True(TestImages.Contains(original, TestImages.Gps));
        Assert.False(TestImages.Contains(stripped, TestImages.Gps));
        Assert.True(TestImages.Contains(stripped, "JFIF"));
        Assert.True(TestImages.Contains(stripped, "IMAGEDATA"));
        Assert.Equal(FileInspector.Jpeg, FileInspector.DetectType(stripped));
        Assert.Equal([0xFF, 0xD9], stripped[^2..]);
    }

    [Fact]
    public void Png_loses_EXIF_and_text_chunks()
    {
        var stripped = FileInspector.StripMetadata(TestImages.PngWithMetadata(), FileInspector.Png);

        Assert.False(TestImages.Contains(stripped, TestImages.Gps));
        Assert.False(TestImages.Contains(stripped, "Author"));
        Assert.True(TestImages.Contains(stripped, "IHDR"));
        Assert.True(TestImages.Contains(stripped, "PIXELS"));
        Assert.True(TestImages.Contains(stripped, "IEND"));
    }

    [Fact]
    public void WebP_loses_EXIF_and_its_flag_and_stays_well_formed()
    {
        var stripped = FileInspector.StripMetadata(TestImages.WebPWithExif(), FileInspector.WebP);

        Assert.False(TestImages.Contains(stripped, TestImages.Gps));
        Assert.True(TestImages.Contains(stripped, "IMAGEDATA!"));
        Assert.Equal((uint)(stripped.Length - 8), BinaryPrimitives.ReadUInt32LittleEndian(stripped.AsSpan(4, 4)));
        Assert.Equal(0, stripped[20] & 0x08); // The "EXIF present" flag in the VP8X chunk is cleared.
    }

    [Fact]
    public void Pdf_is_left_unchanged()
    {
        var original = TestImages.Pdf();

        var stripped = FileInspector.StripMetadata(original, FileInspector.Pdf);

        Assert.Equal(original, stripped);
    }
}
