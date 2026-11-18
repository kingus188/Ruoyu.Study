using ImageMagick;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.TestFixtures;
using Xunit;

namespace Ruoyu.Study.Common.Tests;

public sealed class QuestionCropTests
{
    [Fact]
    public void CropQuestion_UsesOriginalPixelsAndDoesNotMutateTheSource()
    {
        using var input = RasterFixture.Create(40, 20);
        using var source = GuardedImageDecoder.Load(input.ToByteArray(MagickFormat.Png));
        var region = source.CropQuestion(500, 0, 1000, 1000);
        using var cropped = GuardedImageDecoder.Load(region.Data);
        Assert.Equal(20, cropped.Width); Assert.Equal(20, cropped.Height);
        Assert.Equal(40, source.Width); Assert.Equal(20, source.Height);
        var whole = source.CropQuestion(0, 0, 1000, 1000);
        Assert.Equal(40, whole.Width); Assert.Equal(20, whole.Height);
    }

    [Fact]
    public void CropQuestion_AccountsForDisplayedExifOrientation()
    {
        using var input = RasterFixture.Create(40, 20);
        var exif = new ExifProfile(); exif.SetValue(ExifTag.Orientation, (ushort)6); input.SetProfile(exif);
        input.Orientation = Orientation.RightTop;
        using var source = GuardedImageDecoder.Load(input.ToByteArray(MagickFormat.Jpeg));
        var whole = source.CropQuestion(0, 0, 1000, 1000);
        Assert.Equal(20, whole.Width); Assert.Equal(40, whole.Height);
    }

    [Theory]
    [InlineData(-1, 0, 1000, 1000)]
    [InlineData(0, 0, 1001, 1000)]
    [InlineData(500, 0, 500, 1000)]
    [InlineData(0, 100, 1000, 0)]
    public void CropQuestion_RejectsInvalidRegions(int x1, int y1, int x2, int y2)
    {
        using var input = RasterFixture.Create(20, 20);
        using var source = GuardedImageDecoder.Load(input.ToByteArray(MagickFormat.Png));
        Assert.Throws<ArgumentException>(() => source.CropQuestion(x1, y1, x2, y2));
    }

    [Fact]
    public void LoadQuestion_RejectsSmallCompressedImageWithExcessiveDimensions()
    {
        using var input = RasterFixture.Create(9000, 1);
        var bytes = input.ToByteArray(MagickFormat.Png);
        Assert.True(bytes.Length < 100_000);
        var error = Assert.Throws<ArgumentException>(() => GuardedImageDecoder.LoadQuestion(bytes));
        Assert.Contains("pixel bounds", error.Message);
    }

    [Fact]
    public void LoadQuestion_RejectsAnimatedWebpBeforePixelDecoding()
    {
        using var frames = new MagickImageCollection();
        frames.Add(RasterFixture.Create(4, 4)); frames.Add(RasterFixture.Create(4, 4, red: 80));
        var bytes = frames.ToByteArray(MagickFormat.WebP);
        Assert.Throws<ArgumentException>(() => GuardedImageDecoder.LoadQuestion(bytes));
    }
}
