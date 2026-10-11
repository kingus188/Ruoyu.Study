using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.TestFixtures;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace Ruoyu.Study.Common.Tests;

public sealed class GuardedImageDecoderTests
{
    public static IEnumerable<object[]> Malformed() => BigTiffFixture.Malformed();

    [Theory]
    [MemberData(nameof(Malformed))]
    public async Task MalformedBigTiff_IsRejectedBySyncAndAsyncDecode(byte[] bytes)
    {
        Assert.Throws<InvalidDataException>(() => GuardedImageDecoder.Load(bytes));
        using var stream = new MemoryStream(bytes);
        await Assert.ThrowsAsync<InvalidDataException>(() => GuardedImageDecoder.LoadAsync(stream));
        Assert.Equal(0, stream.Position);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    [InlineData(false, 2)]
    public async Task ValidBigTiff_PreservesEveryFrameAndPixel(bool little, int frames)
    {
        var bytes = BigTiffFixture.Valid(little, frames);
        using var expected = Image.Load<Rgba32>(bytes);
        using var syncDecoded = GuardedImageDecoder.Load(bytes);
        using var sync = syncDecoded.CloneAs<Rgba32>();
        using var stream = new MemoryStream(bytes);
        using var decoded = await GuardedImageDecoder.LoadAsync(stream);
        using var asyncImage = decoded.CloneAs<Rgba32>();
        foreach (var actual in new[] { sync, asyncImage })
        {
            Assert.Equal(expected.Width, actual.Width);
            Assert.Equal(expected.Height, actual.Height);
            Assert.Equal(frames, actual.Frames.Count);
            for (var i = 0; i < frames; i++) Assert.Equal(expected.Frames[i][0, 0], actual.Frames[i][0, 0]);
        }
    }

    public static IEnumerable<object[]> BadBounds()
    {
        foreach (var little in new[] { true, false })
        {
            yield return new object[] { BigTiffFixture.Header(little, ulong.MaxValue) };
            yield return new object[] { BigTiffFixture.Header(little, 17) };
            var truncated = BigTiffFixture.Header(little, 16, 31);
            yield return new object[] { truncated };
            foreach (var next in new[] { 16UL, 8UL, ulong.MaxValue, 369UL })
            {
                var bytes = BigTiffFixture.Valid(little, 1);
                BigTiffFixture.Write(bytes, 184, 8, next, little);
                yield return new object[] { bytes };
            }
            var header = BigTiffFixture.Header(little, 16);
            yield return new object[] { header[..12] };
            BigTiffFixture.Write(header, 4, 2, 4, little);
            yield return new object[] { header };
            header = BigTiffFixture.Header(little, 16);
            BigTiffFixture.Write(header, 6, 2, 1, little);
            yield return new object[] { header };
        }
    }

    [Theory]
    [MemberData(nameof(BadBounds))]
    public void InvalidOffsetsHeadersAndChains_AreRejectedAndPositionRestored(byte[] bytes)
    {
        using var stream = new MemoryStream(new byte[7].Concat(bytes).ToArray());
        stream.Position = 7;
        Assert.Throws<InvalidDataException>(() => GuardedImageDecoder.ValidateBigTiff(stream));
        Assert.Equal(7, stream.Position);
    }

    [Fact]
    public async Task AsyncDecode_UsesCurrentStartAsRelativeOffsetOrigin()
    {
        var bytes = BigTiffFixture.Valid(false, 2);
        using var stream = new MemoryStream(new byte[7].Concat(bytes).ToArray());
        stream.Position = 7;
        using var image = await GuardedImageDecoder.LoadAsync(stream);
        Assert.Equal(2, image.Frames.Count);
        Assert.Equal(1, image.Width);
        Assert.Equal(7, stream.Position);
    }

    [Fact]
    public void TooManyDirectories_AreRejectedAtTheExistingDecoderLimit()
    {
        var bytes = BigTiffFixture.Header(true, 16, 16 + 65534 * 16);
        for (var i = 0; i < 65534; i++)
            BigTiffFixture.Write(bytes, 24 + i * 16, 8, i == 65533 ? 0UL : (ulong)(32 + i * 16), true);
        using var stream = new MemoryStream(bytes);
        Assert.Throws<InvalidDataException>(() => GuardedImageDecoder.ValidateBigTiff(stream));
        Assert.Equal(0, stream.Position);
    }

    [Fact]
    public void Validation_UsesCurrentStartAndHandlesShortReads()
    {
        using var stream = new ShortReadStream(new byte[7].Concat(BigTiffFixture.Valid(false, 2)).ToArray());
        stream.Position = 7;
        GuardedImageDecoder.ValidateBigTiff(stream);
        Assert.Equal(7, stream.Position);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ForwardOnlyInput_IsBufferedOnceAndRemainsCallerOwned(bool malformed)
    {
        var bytes = malformed ? (byte[])Malformed().First()[0] : BigTiffFixture.Valid(true, 2);
        using var stream = new ForwardOnlyStream(bytes);
        if (malformed) await Assert.ThrowsAsync<InvalidDataException>(() => GuardedImageDecoder.LoadAsync(stream));
        else
        {
            using var image = await GuardedImageDecoder.LoadAsync(stream);
            Assert.Equal(2, image.Frames.Count);
        }
        Assert.False(stream.Disposed);
        Assert.Equal(bytes.Length, stream.BytesRead);
    }

    [Fact]
    public async Task Cancellation_DuringForwardOnlyCopyIsPropagatedAndDoesNotDisposeCaller()
    {
        using var cancellation = new CancellationTokenSource();
        using var stream = new ForwardOnlyStream(BigTiffFixture.Valid(true, 1), cancellation);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => GuardedImageDecoder.LoadAsync(stream, cancellation.Token));
        Assert.False(stream.Disposed);
    }

    private sealed class ShortReadStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override int Read(Span<byte> buffer) => base.Read(buffer[..Math.Min(1, buffer.Length)]);
    }

    private sealed class ForwardOnlyStream(byte[] bytes, CancellationTokenSource? cancellation = null) : Stream
    {
        private readonly MemoryStream _inner = new(bytes);
        public bool Disposed { get; private set; }
        public int BytesRead { get; private set; }
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = _inner.Read(buffer, offset, count);
            BytesRead += read;
            cancellation?.Cancel();
            return read;
        }
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(Read(buffer, offset, count));
        }
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            var read = _inner.Read(buffer.Span);
            BytesRead += read;
            cancellation?.Cancel();
            return ValueTask.FromResult(read);
        }
        protected override void Dispose(bool disposing) { Disposed = true; if (disposing) _inner.Dispose(); base.Dispose(disposing); }
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
