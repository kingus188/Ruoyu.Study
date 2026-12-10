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
            return Reply("""{"status":"none","regions":[]}""");
        });
        using var http = new HttpClient(handler);
        Assert.Null(await new WorksheetPrintImageClient(http, Settings()).CreateAsync(Source(), "image/png", "33 + 34 = ?", default));
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task CropsTwoRegionsInReadingOrderWithoutReplacingPixelsOrIncludingTheSurroundings()
    {
        var source = Source();
        using var handler = new Handler((_, _) => Task.FromResult(Reply("""
            {"status":"figures","regions":[[500,0,1000,500],[0,500,500,1000]]}
            """)));
        using var http = new HttpClient(handler);
        var bytes = await new WorksheetPrintImageClient(http, Settings()).CreateAsync(source, "image/png", "Compare the diagrams.", default);
        Assert.NotNull(bytes);
        using var strip = new MagickImage(bytes);
        using var original = new MagickImage(source);
        Assert.Equal(4u, strip.Width);
        Assert.Equal(8u, strip.Height);
        using var resultPixels = strip.GetPixels();
        using var sourcePixels = original.GetPixels();
        for (var row = 0; row < 8; row++)
            for (var col = 0; col < 4; col++)
                Assert.Equal(sourcePixels.GetPixel(row < 4 ? col + 4 : col, row).ToColor(), resultPixels.GetPixel(col, row).ToColor());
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
    [InlineData("not-json", 502)]
    [InlineData("{\"status\":\"none\",\"regions\":[[100,100,200,200]]}", 502)]
    [InlineData("{\"status\":\"figures\",\"regions\":[]}", 502)]
    [InlineData("{\"status\":\"figures\",\"regions\":[[100,100,1001,500]]}", 502)]
    [InlineData("{\"status\":\"figures\",\"regions\":[[600,100,400,500]]}", 502)]
    [InlineData("{\"status\":\"figures\",\"regions\":[[0,0,1000,1000]]}", 422)]
    [InlineData("{\"status\":\"figures\",\"regions\":[[0,0,1000,500],[0,500,1000,1000]]}", 422)]
    [InlineData("{\"status\":\"figures\",\"regions\":[[0,0,500,500],[400,400,800,800]]}", 422)]
    [InlineData("{\"status\":\"uncertain\",\"regions\":[]}", 422)]
    public async Task RejectsInvalidOrUnsafeRegionsInsteadOfSilentlyDroppingFigures(string result, int status)
    {
        using var handler = new Handler((_, _) => Task.FromResult(Reply(result)));
        using var http = new HttpClient(handler);
        var failure = await Assert.ThrowsAsync<WorksheetPrintImageClient.Failure>(() =>
            new WorksheetPrintImageClient(http, Settings()).CreateAsync(Source(), "image/png", "", default));
        Assert.Equal(status, failure.StatusCode);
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
        Assert.DoesNotContain("upstream-sensitive", failure.Message);
        Assert.Equal(1, handler.Calls);
    }
}
