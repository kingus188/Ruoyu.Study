using System.Text;
using System.Text.Json;
using ImageMagick;
using Moq;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.TestFixtures;
using Xunit;

namespace Ruoyu.Study.Common.Tests;

public sealed class ImageCompatibilityTests
{
    [Fact]
    public void FrozenLegacyPixels_DimensionsColorAlphaDepthAndExifStayCompatible()
    {
        // Fixed pre-migration output from version 3.1.12; no old runtime dependency.
        using var resource = typeof(ImageCompatibilityTests).Assembly.GetManifestResourceStream(
            "Ruoyu.Study.Common.Tests.ImageCompatibilityGolden.json")!;
        using var cases = JsonDocument.Parse(resource);
        foreach (var item in cases.RootElement.EnumerateArray())
        {
            var input = Convert.FromBase64String(item.GetProperty("input").GetString()!);
            using var image = GuardedImageDecoder.Load(input);
            if (item.GetProperty("operation").GetString() == "rotate") image.Rotate(90);
            else image.ResizeMax(400);
            using var actual = new MagickImage(image.ToJpeg());
            using var expected = new MagickImage(Convert.FromBase64String(item.GetProperty("jpeg").GetString()!));
            Assert.Equal(expected.Width, actual.Width);
            Assert.Equal(expected.Height, actual.Height);
            Assert.True(expected.Orientation == actual.Orientation, $"{item.GetProperty("name").GetString()}: expected {expected.Orientation}, actual {actual.Orientation}");
            if (expected.GetColorProfile() is { } profile)
                {
                Assert.True(actual.GetColorProfile() is not null, $"{item.GetProperty("name").GetString()}: missing ICC");
                Assert.Equal(profile.ToByteArray(), actual.GetColorProfile()!.ToByteArray());
            }
            var a = actual.GetPixels().ToByteArray(PixelMapping.RGB)!;
            var e = expected.GetPixels().ToByteArray(PixelMapping.RGB)!;
            var mean = a.Zip(e, (x, y) => Math.Abs(x - y)).Average();
            Assert.True(mean <= 3.0, $"{item.GetProperty("name").GetString()}: mean RGB error {mean}");
        }
    }

    [Fact]
    public void LargerLegalRasterAndMultiframeInput_RemainSupported()
    {
        using var source = RasterFixture.Create(4000, 3000);
        using var image = GuardedImageDecoder.Load(source.ToByteArray(MagickFormat.Png));
        image.ResizeMax(768, false);
        using var jpeg = new MagickImage(image.ToJpeg(85));
        Assert.Equal(768U, jpeg.Width); Assert.Equal(576U, jpeg.Height);
        using var frames = GuardedImageDecoder.Load(BigTiffFixture.Valid(true, 100));
        Assert.Equal(100, frames.FrameCount);
    }

    [Fact]
    public async Task NativeResourceExhaustion_IsCaughtByExistingThumbnailFallback()
    {
        // 2.5 billion pixels need more than the fixed native cache budgets. A tiny
        // header reaches the real native resource check without allocating test pixels.
        var bytes = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAw1AAAMNQCAIAAADEzaqdAAAADElEQVR4nGNgYGAAAAAEAAH2FzhVAAAAAElFTkSuQmCC");
        var rejected = Assert.Throws<MagickCacheErrorException>(() => GuardedImageDecoder.Load(bytes));
        Assert.Contains("cache resources exhausted", rejected.Message);
        var oss = new Moq.Mock<IOssService>();
        oss.Setup(x => x.DownloadAsync("uploads/large.png")).ReturnsAsync(() => new MemoryStream(bytes));
        oss.Setup(x => x.GetPresignedUrlAsync("uploads/large.png", 3600)).ReturnsAsync("original-url");
        var result = await ThumbnailHelper.GetOrGenerateThumbnailAsync("uploads/large.png", "small", oss.Object);
        Assert.Equal("original-url", result.url);
        oss.Verify(x => x.UploadAsync(Moq.It.IsAny<Stream>(), Moq.It.IsAny<string>(), Moq.It.IsAny<string>(),
            Moq.It.IsAny<OssBucket>(), Moq.It.IsAny<string?>()), Moq.Times.Never);
        using var recovered = GuardedImageDecoder.Load(BigTiffFixture.Valid(true, 1));
        Assert.Equal(1, recovered.Width);
    }

    [Theory]
    [InlineData(75)] [InlineData(92)]
    public void JpegQuality_IsPreservedUnlessExplicitlyOverridden(uint quality)
    {
        using var input = RasterFixture.Create(100, 100);
        input.Quality = quality;
        using var decoded = GuardedImageDecoder.Load(input.ToByteArray(MagickFormat.Jpeg));
        using var normal = new MagickImage(decoded.ToJpeg());
        using var vl = new MagickImage(decoded.ToJpeg(85));
        Assert.Equal(quality, normal.Quality);
        Assert.Equal(85U, vl.Quality);
    }

    [Fact]
    public async Task Policy_IsImmutableAcrossConcurrentReadsAndRejectsVectorInputs()
    {
        using var input = RasterFixture.Create(1600, 1000);
        var png = input.ToByteArray(MagickFormat.Png);
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
        {
            using var image = GuardedImageDecoder.Load(png);
            image.ResizeMax(768, false);
            using var jpeg = new MagickImage(image.ToJpeg(85));
            Assert.Equal(768U, jpeg.Width); Assert.Equal(480U, jpeg.Height);
            Assert.Throws<MagickPolicyErrorException>(() => GuardedImageDecoder.Load(Encoding.UTF8.GetBytes(
                "<svg xmlns='http://www.w3.org/2000/svg' width='10' height='10'><rect width='10' height='10'/></svg>")));
        })));
        Assert.Equal(1UL, ResourceLimits.Thread);
        Assert.Equal(256UL * 1024 * 1024, ResourceLimits.Memory);
        Assert.Equal(65534UL, ResourceLimits.ListLength);
        Assert.Equal(120UL, ResourceLimits.Time);
    }
}
