using System.Net;
using System.Reflection;
using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Ruoyu.Study.Common.Ai;
using Xunit;

namespace Ruoyu.Study.Ai.Shared.Tests;

public class OpenAiSseReaderTests
{
    private static readonly ILogger<OpenAiSseReader> Logger = NullLogger<OpenAiSseReader>.Instance;

    private static HttpContent CreateSseContent(string sseText)
    {
        var bytes = Encoding.UTF8.GetBytes(sseText);
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/event-stream");
        return content;
    }

    [Fact]
    public void Constructor_NonPositiveIdleTimeout_DefaultsTo60()
    {
        var reader = new OpenAiSseReader(Logger, idleTimeoutSeconds: 0);
        var field = typeof(OpenAiSseReader).GetField("_idleTimeoutSeconds",
            BindingFlags.NonPublic | BindingFlags.Instance);
        field!.GetValue(reader).Should().Be(60);
    }

    [Fact]
    public void Constructor_PositiveIdleTimeout_KeepsProvidedValue()
    {
        var reader = new OpenAiSseReader(Logger, idleTimeoutSeconds: 30);
        var field = typeof(OpenAiSseReader).GetField("_idleTimeoutSeconds",
            BindingFlags.NonPublic | BindingFlags.Instance);
        field!.GetValue(reader).Should().Be(30);
    }

    [Fact]
    public async Task ReadAllAsync_NormalSseWithDone_ReturnsConcatenatedContent()
    {
        var sse = "data: {\"choices\":[{\"delta\":{\"content\":\"Hello\"}}]}\n\n" +
                  "data: {\"choices\":[{\"delta\":{\"content\":\" World\"}}]}\n\n" +
                  "data: [DONE]\n\n";
        var reader = new OpenAiSseReader(Logger, idleTimeoutSeconds: 30);

        using var content = CreateSseContent(sse);
        var result = await reader.ReadAllAsync(content, CancellationToken.None);

        result.Should().Be("Hello World");
    }

    [Fact]
    public async Task ReadAllAsync_EmptyDataLines_SkipsGracefully()
    {
        // Mix of blank lines, non-data lines, and data lines
        var sse = "\n\n" +
                  ":keepalive comment\n\n" +
                  "data: {\"choices\":[{\"delta\":{\"content\":\"ok\"}}]}\n\n" +
                  "\n\n" +
                  "data: [DONE]\n\n";
        var reader = new OpenAiSseReader(Logger, idleTimeoutSeconds: 30);

        using var content = CreateSseContent(sse);
        var result = await reader.ReadAllAsync(content, CancellationToken.None);

        result.Should().Be("ok");
    }

    [Fact]
    public async Task ReadAllAsync_MalformedJson_SkipsAndContinues()
    {
        // First chunk is malformed JSON, second chunk is valid
        var sse = "data: {not valid json}\n\n" +
                  "data: {\"choices\":[{\"delta\":{\"content\":\"recovered\"}}]}\n\n" +
                  "data: [DONE]\n\n";
        var reader = new OpenAiSseReader(Logger, idleTimeoutSeconds: 30);

        using var content = CreateSseContent(sse);
        var result = await reader.ReadAllAsync(content, CancellationToken.None);

        result.Should().Be("recovered");
    }

    [Fact]
    public async Task ReadAllAsync_EmptyStream_ReturnsEmptyString()
    {
        var reader = new OpenAiSseReader(Logger, idleTimeoutSeconds: 30);

        using var content = CreateSseContent(string.Empty);
        var result = await reader.ReadAllAsync(content, CancellationToken.None);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task ReadAllAsync_NoDoneMarker_StillReturnsAccumulatedContent()
    {
        // Stream ends without [DONE] but EOF should terminate the loop
        var sse = "data: {\"choices\":[{\"delta\":{\"content\":\"no done\"}}]}\n\n";
        var reader = new OpenAiSseReader(Logger, idleTimeoutSeconds: 30);

        using var content = CreateSseContent(sse);
        var result = await reader.ReadAllAsync(content, CancellationToken.None);

        result.Should().Be("no done");
    }

    [Fact]
    public async Task ReadAllAsync_StalledAsyncStream_ThrowsIdleTimeoutAsync()
    {
        using var content = new StreamContent(new StalledStream());
        var reader = new OpenAiSseReader(Logger, idleTimeoutSeconds: 1);

        var error = await Assert.ThrowsAsync<TimeoutException>(() =>
            reader.ReadAllAsync(content, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Contains("1s (idle timeout)", error.Message);
    }

    [Fact]
    public async Task ReadAllAsync_CallerCancelsStalledStream_PreservesCancellationAsync()
    {
        using var content = new StreamContent(new StalledStream());
        using var cts = new CancellationTokenSource();
        var reader = new OpenAiSseReader(Logger, idleTimeoutSeconds: 30);
        var read = reader.ReadAllAsync(content, cts.Token);
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    private sealed class StalledStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            throw new InvalidOperationException("SSE reads must stay asynchronous.");

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return 0;
        }

        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
