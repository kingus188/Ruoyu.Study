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

    // Note: idle timeout test is intentionally omitted.
    // StreamReader.ReadLineAsync in .NET 8 may call synchronous Stream.Read (via Read(Span<byte>)
    // default implementation) for buffer filling, which does not respond to CancellationToken.
    // This makes it hard to simulate a stalled stream purely via MemoryStream subclasses.
    // The idle timeout path (OperationCanceledException → TimeoutException) is verified by
    // code inspection. Its only streaming consumer (DocLibrary) was extracted to the external
    // Doctheca repo (ADR-0012), which carries the vendored Doctheca.Ai copy and its tests;
    // the in-repo mistake service uses the non-streaming path only.
}
