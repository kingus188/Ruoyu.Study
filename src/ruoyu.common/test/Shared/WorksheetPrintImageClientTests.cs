using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ImageMagick;
using ImageMagick.Drawing;
using Microsoft.Extensions.Configuration;
using Ruoyu.Study.MistakeBff.HttpClients;
using Xunit;

namespace Ruoyu.Study.BoundaryTests;

public sealed class WorksheetPrintImageClientTests
{
    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            return send(request, ct);
        }
    }

    private static IConfiguration Settings() => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["WorksheetPrint:BaseUrl"] = "https://provider.invalid/v1",
        ["WorksheetPrint:ApiKey"] = "test-only-key",
        ["WorksheetPrint:VisionModel"] = "locator-model",
    }).Build();

    private static byte[] Source()
    {
        using var image = new MagickImage(MagickColors.Red, 8, 8);
        new Drawables().FillColor(MagickColors.Blue).Rectangle(4, 0, 7, 3)
            .FillColor(MagickColors.Green).Rectangle(0, 4, 3, 7).Draw(image);
        return image.ToByteArray(MagickFormat.Png);
    }

    private static HttpResponseMessage Reply(string result, string finish = "stop", string? refusal = null) => new(HttpStatusCode.OK)
    {
        Content = JsonContent.Create(new { choices = new[] { new { finish_reason = finish, message = new { content = result, refusal } } } }),
    };

    [Fact]
    public async Task ReturnsNoImageForAnExplicitlyTextOnlyCrop()
    {
        var calls = 0;
        using var handler = new Handler(async (request, ct) =>
        {
            Assert.Equal("https://provider.invalid/v1/chat/completions", request.RequestUri!.ToString());
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("test-only-key", request.Headers.Authorization!.Parameter);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            Assert.Equal("locator-model", body.RootElement.GetProperty("model").GetString());
            var content = body.RootElement.GetProperty("messages")[1].GetProperty("content");
            Assert.Contains("33 + 34 = ?", content[0].GetProperty("text").GetString());
            Assert.StartsWith("data:image/png;base64,", content[1].GetProperty("image_url").GetProperty("url").GetString());
            Assert.Equal(2, content.GetArrayLength());
            return Reply(calls++ == 0 ? """{"status":"none","regions":[]}""" : """{"status":"verified"}""");
        });
        using var http = new HttpClient(handler);
        Assert.Null(await new WorksheetPrintImageClient(http, Settings()).CreateAsync(Source(), "image/png", "33 + 34 = ?", default));
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task CropsTwoIndependentRegionsInReadingOrderWithoutReplacingPixels()
    {
        var source = Source();
        var calls = 0;
        using var handler = new Handler(async (request, ct) =>
        {
            if (calls++ == 0) return Reply("""{"status":"figures","regions":[[4,0,8,4],[0,4,4,8]]}""");
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var content = body.RootElement.GetProperty("messages")[1].GetProperty("content");
            Assert.Equal(4, content.GetArrayLength());
            AssertCrop(ImageBytes(content[1]), source, 0, 0, 8, 8);
            AssertCrop(ImageBytes(content[2]), source, 4, 0, 4, 4);
            AssertCrop(ImageBytes(content[3]), source, 0, 4, 4, 4);
            return Reply("""{"status":"verified"}""");
        });
        using var http = new HttpClient(handler);
        var figures = await new WorksheetPrintImageClient(http, Settings()).CreateAsync(source, "image/png", "Compare the diagrams.", default);
        Assert.NotNull(figures);
        Assert.Equal(2, figures.Length);
        AssertCrop(figures[0], source, 4, 0, 4, 4);
        AssertCrop(figures[1], source, 0, 4, 4, 4);
    }

    private static byte[] ImageBytes(JsonElement part) => Convert.FromBase64String(
        part.GetProperty("image_url").GetProperty("url").GetString()!["data:image/png;base64,".Length..]);

    private static void AssertCrop(byte[] bytes, byte[] source, int left, int top, uint width, uint height)
    {
        using var crop = new MagickImage(bytes);
        using var original = new MagickImage(source);
        Assert.Equal(width, crop.Width);
        Assert.Equal(height, crop.Height);
        using var resultPixels = crop.GetPixels();
        using var sourcePixels = original.GetPixels();
        for (var row = 0; row < height; row++)
            for (var col = 0; col < width; col++)
                Assert.Equal(sourcePixels.GetPixel(left + col, top + row).ToColor(), resultPixels.GetPixel(col, row).ToColor());
    }

    [Theory]
    [InlineData("{\"status\":\"figures\",\"regions\":[[4,0,8,2]]}", "{\"status\":\"uncertain\"}", 422, "review_uncertain")]
    [InlineData("{\"status\":\"none\",\"regions\":[]}", "{\"status\":\"uncertain\"}", 422, "review_uncertain")]
    [InlineData("{\"status\":\"figures\",\"regions\":[[4,0,8,4]]}", "{\"status\":\"verified\",\"extra\":true}", 502, "invalid_review_response")]
    [InlineData("{\"status\":\"none\",\"regions\":[]}", "{\"status\":\"verified\",\"extra\":true}", 502, "invalid_review_response")]
    public async Task NoResultEscapesWithoutExplicitVerification(string location, string verdict, int expectedStatus, string reason)
    {
        var calls = 0;
        using var handler = new Handler((_, _) => Task.FromResult(Reply(calls++ == 0 ? location : verdict)));
        using var http = new HttpClient(handler);
        var failure = await Assert.ThrowsAsync<WorksheetPrintImageClient.Failure>(() =>
            new WorksheetPrintImageClient(http, Settings()).CreateAsync(Source(), "image/png", "Compare the diagrams.", default));
        Assert.Equal(expectedStatus, failure.StatusCode);
        Assert.Equal(reason, failure.Reason);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task MissingConfigurationNeverContactsProvider()
    {
        using var handler = new Handler((_, _) => throw new InvalidOperationException());
        using var http = new HttpClient(handler);
        var failure = await Assert.ThrowsAsync<WorksheetPrintImageClient.Failure>(() =>
            new WorksheetPrintImageClient(http, new ConfigurationBuilder().Build()).CreateAsync(Source(), "image/png", "", default));
        Assert.Equal(503, failure.StatusCode);
        Assert.Equal(0, handler.Calls);
    }

    [Theory]
    [InlineData("not-json", 502, "invalid_json")]
    [InlineData("{\"status\":\"none\",\"regions\":[[1,1,2,2]]}", 502, "invalid_locator_response")]
    [InlineData("{\"status\":\"figures\",\"regions\":[]}", 502, "invalid_locator_response")]
    [InlineData("{\"status\":\"figures\",\"regions\":[[1,1,9,5]]}", 502, "invalid_coordinates")]
    [InlineData("{\"status\":\"figures\",\"regions\":[[1,1,6,9]]}", 502, "invalid_coordinates")]
    [InlineData("{\"status\":\"figures\",\"regions\":[[6,1,4,5]]}", 502, "invalid_coordinates")]
    [InlineData("{\"status\":\"figures\",\"regions\":[[0,0,8,8]]}", 422, "unsafe_whole_source")]
    [InlineData("{\"status\":\"figures\",\"regions\":[[0,0,8,4],[0,4,8,8]]}", 422, "unsafe_whole_source")]
    [InlineData("{\"status\":\"figures\",\"regions\":[[0,0,5,5],[4,4,8,8]]}", 422, "unsafe_overlap")]
    [InlineData("{\"status\":\"uncertain\",\"regions\":[]}", 422, "locator_uncertain")]
    public async Task RejectsInvalidOrUnsafeRegionsInsteadOfSilentlyDroppingFigures(string result, int status, string reason)
    {
        using var handler = new Handler((_, _) => Task.FromResult(Reply(result)));
        using var http = new HttpClient(handler);
        var failure = await Assert.ThrowsAsync<WorksheetPrintImageClient.Failure>(() =>
            new WorksheetPrintImageClient(http, Settings()).CreateAsync(Source(), "image/png", "", default));
        Assert.Equal(status, failure.StatusCode);
        Assert.Equal(reason, failure.Reason);
        Assert.Equal(1, handler.Calls);
    }

    [Theory]
    [InlineData("length", null)]
    [InlineData("stop", "refused")]
    public async Task DoesNotMistakeAnIncompleteOrRefusedResponseForNoFigure(string finish, string? refusal)
    {
        using var handler = new Handler((_, _) => Task.FromResult(Reply("""{"status":"none","regions":[]}""", finish, refusal)));
        using var http = new HttpClient(handler);
        var failure = await Assert.ThrowsAsync<WorksheetPrintImageClient.Failure>(() =>
            new WorksheetPrintImageClient(http, Settings()).CreateAsync(Source(), "image/png", "", default));
        Assert.Equal(502, failure.StatusCode);
    }

    [Fact]
    public async Task ProviderFailuresAreNotRetriedOrLeaked()
    {
        using var handler = new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            Content = new StringContent("upstream-sensitive-diagnostic"),
        }));
        using var http = new HttpClient(handler);
        var failure = await Assert.ThrowsAsync<WorksheetPrintImageClient.Failure>(() =>
            new WorksheetPrintImageClient(http, Settings()).CreateAsync(Source(), "image/png", "", default));
        Assert.Equal(429, failure.StatusCode);
        Assert.Equal("provider_status", failure.Reason);
        Assert.DoesNotContain("upstream-sensitive", failure.Message);
        Assert.Equal(1, handler.Calls);
    }
}
