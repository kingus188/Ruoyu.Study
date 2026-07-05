using System.Text.Json;
using FluentAssertions;
using Ruoyu.Study.Common.Ai;
using Xunit;

namespace Ruoyu.Study.Ai.Shared.Tests;

public class OpenAiResponseModelsTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    private static OpenAiApiResponse? Deserialize(string json)
        => JsonSerializer.Deserialize<OpenAiApiResponse>(json, JsonOptions);

    [Fact]
    public void MessageContent_StringFormat_ReturnsString()
    {
        var json = """{"choices":[{"message":{"content":"hello world"},"finish_reason":"stop"}]}""";
        var resp = Deserialize(json);
        resp.Should().NotBeNull();
        resp!.Choices.Should().HaveCount(1);
        resp.Choices![0].Message!.Content.Should().Be("hello world");
        resp.Choices[0].FinishReason.Should().Be("stop");
    }

    [Fact]
    public void MessageContent_ArrayWithTypeText_ReturnsText()
    {
        var json = """{"choices":[{"message":{"content":[{"type":"text","text":"hello"}]}}]}""";
        var resp = Deserialize(json);
        resp!.Choices![0].Message!.Content.Should().Be("hello");
    }

    [Fact]
    public void MessageContent_ArrayWithTypeTextAndContentProperty_ReturnsContent()
    {
        // Some providers use "content" instead of "text" inside content parts
        var json = """{"choices":[{"message":{"content":[{"type":"text","content":"fallback-content"}]}}]}""";
        var resp = Deserialize(json);
        resp!.Choices![0].Message!.Content.Should().Be("fallback-content");
    }

    [Fact]
    public void MessageContent_ArrayOfPlainStrings_JoinsWithNewline()
    {
        var json = """{"choices":[{"message":{"content":["line1","line2"]}}]}""";
        var resp = Deserialize(json);
        resp!.Choices![0].Message!.Content.Should().Be("line1\nline2");
    }

    [Fact]
    public void MessageContent_Null_ReturnsNull()
    {
        var json = """{"choices":[{"message":{"content":null}}]}""";
        var resp = Deserialize(json);
        resp!.Choices![0].Message!.Content.Should().BeNull();
    }

    [Fact]
    public void MessageContent_ArrayWithUnknownType_FallsBackToStringValue()
    {
        // No type=text element; should fall back to elements with "text" property of string kind.
        var json = """{"choices":[{"message":{"content":[{"type":"image_url","image_url":{"url":"http://x"}},{"text":"alt-text"}]}}]}""";
        // The above JSON is malformed (array inside array). Provide a valid form instead.
        json = """{"choices":[{"message":{"content":[{"type":"image_url","image_url":{"url":"http://x"}},{"text":"alt-text"}]}}]}""";

        // This JSON is structurally invalid; rewrite to a valid one to test fallback.
        json = """{"choices":[{"message":{"content":[{"type":"image_url","text":"alt-text"}]}}]}""";
        var resp = Deserialize(json);
        // No element with type=text, but second pass picks up element with text property of string kind.
        resp!.Choices![0].Message!.Content.Should().Be("alt-text");
    }
}
