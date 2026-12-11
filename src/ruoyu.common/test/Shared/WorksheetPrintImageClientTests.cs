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
            return Reply(calls++ == 0 ? """{"status":"none","regions":[]}""" : """{"status":"verified","reason":"none","regions":[]}""");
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
            if (calls++ == 0) return Reply("""{"status":"figures","regions":[{"bounds":[4,0,8,4],"labels":[]},{"bounds":[0,4,4,8],"labels":[]}]}""");
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var content = body.RootElement.GetProperty("messages")[1].GetProperty("content");
            Assert.Equal(4, content.GetArrayLength());
            AssertCrop(ImageBytes(content[1]), source, 0, 0, 8, 8);
            AssertCrop(ImageBytes(content[2]), source, 4, 0, 4, 4);
            AssertCrop(ImageBytes(content[3]), source, 0, 4, 4, 4);
            return Reply("""{"status":"verified","reason":"none","regions":[{"bounds":[4,0,8,4],"labels":[]},{"bounds":[0,4,4,8],"labels":[]}]}""");
        });
        using var http = new HttpClient(handler);
        var figures = await new WorksheetPrintImageClient(http, Settings()).CreateAsync(source, "image/png", "Compare the diagrams.", default);
        Assert.NotNull(figures);
        Assert.Equal(2, figures.Length);
        AssertCrop(figures[0], source, 4, 0, 4, 4);
        AssertCrop(figures[1], source, 0, 4, 4, 4);
    }

    [Fact]
    public async Task PreservesLabelInkWhenBothLocatorBoxesUnderestimateItsExtent()
    {
        using var image = new MagickImage(MagickColors.White, 512, 400);
        new Drawables().FillColor(MagickColors.Blue).Rectangle(156, 180, 438, 348)
            .FillColor(MagickColors.Green).Rectangle(443, 269, 448, 276).Draw(image);
        var source = image.ToByteArray(MagickFormat.Png);
        var calls = 0;
        using var handler = new Handler(async (request, ct) =>
        {
            if (calls++ == 0)
                return Reply("""{"status":"figures","regions":[{"bounds":[156,180,448,349],"labels":[{"text":"S","bounds":[440,267,447,277]}]}]}""");
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var content = body.RootElement.GetProperty("messages")[1].GetProperty("content");
            AssertCrop(ImageBytes(content[2]), source, 156, 180, 296, 169);
            return Reply("""{"status":"verified","reason":"none","regions":[{"bounds":[156,180,449,349],"labels":[{"text":"S","bounds":[443,269,449,277]}]}]}""");
        });
        using var http = new HttpClient(handler);
        var figures = await new WorksheetPrintImageClient(http, Settings()).CreateAsync(source, "image/png", "Find S.", default);
        Assert.NotNull(figures);
        Assert.Equal(1, figures.Length);
        AssertCrop(figures[0], source, 156, 180, 296, 169);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task IncludesLabelClearanceOnEverySideClampedToTheSource()
    {
        const string regions = """[{"bounds":[2,2,6,6],"labels":[{"text":"L","bounds":[0,3,3,4]},{"text":"T","bounds":[3,0,4,3]},{"text":"R","bounds":[5,3,8,4]},{"text":"B","bounds":[3,5,4,6]}]}]""";
        var source = Source();
        var calls = 0;
        using var handler = new Handler((_, _) => Task.FromResult(Reply(calls++ == 0
            ? $$"""{"status":"figures","regions":{{regions}}}"""
            : $$"""{"status":"verified","reason":"none","regions":{{regions}}}""")));
        using var http = new HttpClient(handler);
        var figures = await new WorksheetPrintImageClient(http, Settings()).CreateAsync(source, "image/png", "Compare the labels.", default);
        Assert.NotNull(figures);
        Assert.Equal(1, figures.Length);
        AssertCrop(figures[0], source, 0, 0, 8, 7);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task MatchesRepeatedLabelTextsToDistinctOverlappingEvidenceRegardlessOfLabelOrder()
    {
        var source = Source();
        var calls = 0;
        using var handler = new Handler((_, _) => Task.FromResult(Reply(calls++ == 0
            ? """{"status":"figures","regions":[{"bounds":[1,1,7,6],"labels":[{"text":"S","bounds":[2,2,4,3]},{"text":"S","bounds":[4,2,6,3]}]}]}"""
            : """{"status":"verified","reason":"none","regions":[{"bounds":[1,1,7,6],"labels":[{"text":"S","bounds":[3,2,5,3]},{"text":"S","bounds":[2,2,3,3]}]}]}""")));
        using var http = new HttpClient(handler);
        var figures = await new WorksheetPrintImageClient(http, Settings()).CreateAsync(source, "image/png", "Compare both S labels.", default);
        Assert.NotNull(figures);
        Assert.Equal(1, figures.Length);
        AssertCrop(figures[0], source, 1, 1, 6, 5);
        Assert.Equal(2, handler.Calls);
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
    [InlineData("""{"status":"figures","regions":[{"bounds":[4,0,8,2],"labels":[]}]}""", """{"status":"uncertain","reason":"uncertain","regions":[]}""", 422, "review_uncertain")]
    [InlineData("""{"status":"none","regions":[]}""", """{"status":"uncertain","reason":"uncertain","regions":[]}""", 422, "review_uncertain")]
    [InlineData("""{"status":"figures","regions":[{"bounds":[4,0,8,4],"labels":[]}]}""", """{"status":"verified","reason":"none","regions":[{"bounds":[4,0,8,4],"labels":[]}],"extra":true}""", 502, "invalid_review_response")]
    [InlineData("""{"status":"none","regions":[]}""", """{"status":"verified","reason":"none","regions":[],"extra":true}""", 502, "invalid_review_response")]
    [InlineData("""{"status":"figures","regions":[{"bounds":[4,0,8,4],"labels":[]}]}""", """{"status":"verified"}""", 502, "invalid_review_response")]
    [InlineData("""{"status":"none","regions":[]}""", """{"status":"verified"}""", 502, "invalid_review_response")]
    [InlineData("""{"status":"none","regions":[]}""", """{"status":"verified","reason":"none"}""", 502, "invalid_review_response")]
    [InlineData("""{"status":"none","regions":[]}""", """{"status":"verified","regions":[]}""", 502, "invalid_review_response")]
    [InlineData("""{"status":"none","regions":[]}""", """{"status":"verified","status":"verified","reason":"none","regions":[]}""", 502, "invalid_review_response")]
    [InlineData("""{"status":"none","regions":[]}""", """{"status":"verified","reason":"none","reason":"none","regions":[]}""", 502, "invalid_review_response")]
    [InlineData("""{"status":"none","regions":[]}""", """{"status":"verified","reason":"none","regions":[],"regions":[]}""", 502, "invalid_review_response")]
    [InlineData("""{"status":"none","regions":[]}""", """{"status":"verified","reason":"none","regions":[{"bounds":[1,1,2,2],"labels":[]}]}""", 422, "review_figure_mismatch")]
    public async Task NoResultEscapesWithoutExplicitVerification(string location, string verdict, int expectedStatus, string reason)
    {
        await AssertFailureAsync(location, verdict, expectedStatus, reason);
    }

    [Theory]
    [InlineData("""[{"bounds":[1,2,6,6],"labels":[{"text":"S","bounds":[4,3,6,4]}]}]""", "review_evidence_outside_crop")]
    [InlineData("""[{"bounds":[2,2,6,6],"labels":[{"text":"S","bounds":[5,3,8,4]}]}]""", "review_evidence_outside_crop")]
    [InlineData("""[{"bounds":[2,2,6,6],"labels":[{"text":"S","bounds":[4,3,6,4]},{"text":"T","bounds":[1,3,3,4]}]}]""", "review_evidence_outside_crop")]
    [InlineData("""[{"bounds":[2,2,6,6],"labels":[]}]""", "review_missing_label")]
    [InlineData("""[{"bounds":[2,2,6,6],"labels":[{"text":"s","bounds":[4,3,6,4]}]}]""", "review_missing_label")]
    [InlineData("""[{"bounds":[2,2,6,6],"labels":[{"text":"S","bounds":[2,3,3,4]}]}]""", "review_missing_label")]
    [InlineData("""[{"bounds":[2,2,6,6],"labels":[{"text":"S","bounds":[2,3,4,4]}]}]""", "review_missing_label")]
    [InlineData("[]", "review_figure_mismatch")]
    [InlineData("""[{"bounds":[2,2,6,6],"labels":[{"text":"S","bounds":[4,3,6,4]}]},{"bounds":[1,1,2,2],"labels":[]}]""", "review_figure_mismatch")]
    public async Task BlocksVerifiedReviewsWithoutCompleteContainedFigureEvidence(string regions, string reason)
    {
        await AssertFailureAsync(
            """{"status":"figures","regions":[{"bounds":[2,2,6,6],"labels":[{"text":"S","bounds":[4,3,6,4]}]}]}""",
            $$"""{"status":"verified","reason":"none","regions":{{regions}}}""", 422, reason);
    }

    [Theory]
    [InlineData("""[{"bounds":[4,0,8,4],"labels":[]}]""", "review_figure_mismatch")]
    [InlineData("""[{"bounds":[0,4,4,8],"labels":[]},{"bounds":[4,0,8,4],"labels":[]}]""", "review_evidence_outside_crop")]
    public async Task DoesNotAcceptMissingOrReorderedFigureEvidence(string regions, string reason)
    {
        await AssertFailureAsync(
            """{"status":"figures","regions":[{"bounds":[4,0,8,4],"labels":[]},{"bounds":[0,4,4,8],"labels":[]}]}""",
            $$"""{"status":"verified","reason":"none","regions":{{regions}}}""", 422, reason);
    }

    [Theory]
    [InlineData("""[{"text":"S","bounds":[2,2,5,3]}]""")]
    [InlineData("""[{"text":"S","bounds":[2,2,5,3]},{"text":"S","bounds":[2,4,3,5]}]""")]
    public async Task NeverReusesOneReviewLabelForTwoEqualLocatorTexts(string labels)
    {
        await AssertFailureAsync(
            """{"status":"figures","regions":[{"bounds":[1,1,6,6],"labels":[{"text":"S","bounds":[2,2,3,3]},{"text":"S","bounds":[4,2,5,3]}]}]}""",
            $$"""{"status":"verified","reason":"none","regions":[{"bounds":[1,1,6,6],"labels":{{labels}}}]}""", 422, "review_missing_label");
    }

    [Theory]
    [InlineData("missing_content")]
    [InlineData("clipped_content")]
    [InlineData("unwanted_content")]
    [InlineData("unreadable")]
    [InlineData("uncertain")]
    public async Task PreservesAllowlistedUncertainReviewReasons(string reason)
    {
        await AssertFailureAsync(
            """{"status":"figures","regions":[{"bounds":[1,1,6,6],"labels":[]}]}""",
            $$"""{"status":"uncertain","reason":"{{reason}}","regions":[]}""", 422, "review_" + reason);
    }

    [Theory]
    [InlineData("verified", "missing_content")]
    [InlineData("verified", "clipped_content")]
    [InlineData("verified", "unwanted_content")]
    [InlineData("verified", "unreadable")]
    [InlineData("verified", "uncertain")]
    [InlineData("uncertain", "none")]
    [InlineData("verified", "upstream-sensitive-diagnostic")]
    [InlineData("uncertain", "upstream-sensitive-diagnostic")]
    public async Task RejectsContradictoryOrUntrustedReviewReasonsWithoutLeakingThem(string status, string reason)
    {
        var failure = await AssertFailureAsync("""{"status":"none","regions":[]}""",
            $$"""{"status":"{{status}}","reason":"{{reason}}","regions":[]}""", 502, "invalid_review_response");
        Assert.DoesNotContain("upstream-sensitive-diagnostic", failure.Message);
    }

    private static async Task<WorksheetPrintImageClient.Failure> AssertFailureAsync(string location, string? verdict, int status, string reason)
    {
        var calls = 0;
        using var handler = new Handler((_, _) => Task.FromResult(Reply(calls++ == 0
            ? location : verdict ?? throw new InvalidOperationException("Unsafe locator output reached the reviewer."))));
        using var http = new HttpClient(handler);
        var failure = await Assert.ThrowsAsync<WorksheetPrintImageClient.Failure>(() =>
            new WorksheetPrintImageClient(http, Settings()).CreateAsync(Source(), "image/png", "Compare the diagrams.", default));
        Assert.Equal(status, failure.StatusCode);
        Assert.Equal(reason, failure.Reason);
        Assert.Equal(verdict is null ? 1 : 2, handler.Calls);
        return failure;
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
    [InlineData("""{"status":"none","regions":[{"bounds":[1,1,2,2],"labels":[]}]}""", 502, "invalid_locator_response")]
    [InlineData("""{"status":"uncertain","regions":[{"bounds":[1,1,2,2],"labels":[]}]}""", 502, "invalid_locator_response")]
    [InlineData("""{"status":"figures","regions":[]}""", 502, "invalid_locator_response")]
    [InlineData("""{"status":"figures","regions":[{"bounds":[1,1,9,5],"labels":[]}]}""", 502, "invalid_coordinates")]
    [InlineData("""{"status":"figures","regions":[{"bounds":[1,1,6,9],"labels":[]}]}""", 502, "invalid_coordinates")]
    [InlineData("""{"status":"figures","regions":[{"bounds":[6,1,4,5],"labels":[]}]}""", 502, "invalid_coordinates")]
    [InlineData("""{"status":"figures","regions":[{"bounds":[0,0,8,8],"labels":[]}]}""", 422, "unsafe_whole_source")]
    [InlineData("""{"status":"figures","regions":[{"bounds":[0,0,8,4],"labels":[]},{"bounds":[0,4,8,8],"labels":[]}]}""", 422, "unsafe_whole_source")]
    [InlineData("""{"status":"figures","regions":[{"bounds":[0,0,5,5],"labels":[]},{"bounds":[4,4,8,8],"labels":[]}]}""", 422, "unsafe_overlap")]
    [InlineData("""{"status":"figures","regions":[{"bounds":[0,0,3,3],"labels":[{"text":"S","bounds":[2,2,5,5]}]},{"bounds":[4,4,8,8],"labels":[]}]}""", 422, "unsafe_overlap")]
    [InlineData("""{"status":"figures","regions":[{"bounds":[1,1,7,7],"labels":[{"text":"S","bounds":[0,0,2,2]},{"text":"T","bounds":[6,6,8,8]}]}]}""", 422, "unsafe_whole_source")]
    [InlineData("""{"status":"figures","regions":[{"bounds":[0,0,7,4],"labels":[{"text":"S","bounds":[6,1,8,2]}]},{"bounds":[1,4,8,8],"labels":[{"text":"T","bounds":[0,5,2,6]}]}]}""", 422, "unsafe_whole_source")]
    [InlineData("""{"status":"figures","regions":[{"bounds":[1,1,3,3],"labels":[{"text":"P","bounds":[2,1,3,3]}]},{"bounds":[3,3,6,6],"labels":[]}]}""", 422, "unsafe_overlap")]
    [InlineData("""{"status":"figures","regions":[{"bounds":[1,1,7,7],"labels":[{"text":"P","bounds":[1,1,7,7]}]}]}""", 422, "unsafe_whole_source")]
    [InlineData("""{"status":"uncertain","regions":[]}""", 422, "locator_uncertain")]
    [InlineData("""{"status":"none","regions":[],"extra":true}""", 502, "invalid_locator_response")]
    [InlineData("""{"status":"none","status":"none","regions":[]}""", 502, "invalid_locator_response")]
    [InlineData("""{"status":"none","regions":[],"regions":[]}""", 502, "invalid_locator_response")]
    public async Task RejectsInvalidOrUnsafeRegionsInsteadOfSilentlyDroppingFigures(string result, int status, string reason)
    {
        await AssertFailureAsync(result, null, status, reason);
    }

    [Theory]
    [InlineData("[1,1,6,6]", false)]
    [InlineData("""{"bounds":[1,1,6,6]}""", false)]
    [InlineData("""{"labels":[]}""", false)]
    [InlineData("""{"bounds":[1,1,6,6],"labels":null}""", false)]
    [InlineData("""{"bounds":[1,1,6,6],"labels":{}}""", false)]
    [InlineData("""{"bounds":[1,1,6,6],"labels":[],"extra":true}""", false)]
    [InlineData("""{"bounds":[1,1,6,6],"bounds":[1,1,6,6],"labels":[]}""", false)]
    [InlineData("""{"bounds":[1,1,6,6],"labels":[],"labels":[]}""", false)]
    [InlineData("""{"bounds":[1,1,6,6],"labels":["S"]}""", false)]
    [InlineData("""{"bounds":[1,1,6,6],"labels":[{"text":"S"}]}""", false)]
    [InlineData("""{"bounds":[1,1,6,6],"labels":[{"bounds":[2,2,3,3]}]}""", false)]
    [InlineData("""{"bounds":[1,1,6,6],"labels":[{"text":"","bounds":[2,2,3,3]}]}""", false)]
    [InlineData("""{"bounds":[1,1,6,6],"labels":[{"text":" \t ","bounds":[2,2,3,3]}]}""", false)]
    [InlineData("""{"bounds":[1,1,6,6],"labels":[{"text":7,"bounds":[2,2,3,3]}]}""", false)]
    [InlineData("""{"bounds":[1,1,6,6],"labels":[{"text":"S","text":"S","bounds":[2,2,3,3]}]}""", false)]
    [InlineData("""{"bounds":[1,1,6,6],"labels":[{"text":"S","bounds":[2,2,3,3],"bounds":[2,2,3,3]}]}""", false)]
    [InlineData("""{"bounds":[1,1,6,6],"labels":[{"text":"S","bounds":[2,2,3,3],"extra":true}]}""", false)]
    [InlineData("""{"bounds":[1,1,6],"labels":[]}""", true)]
    [InlineData("""{"bounds":[-1,1,6,6],"labels":[]}""", true)]
    [InlineData("""{"bounds":[1.5,1,6,6],"labels":[]}""", true)]
    [InlineData("""{"bounds":[1,1,1,6],"labels":[]}""", true)]
    [InlineData("""{"bounds":[1,1,9,6],"labels":[]}""", true)]
    [InlineData("""{"bounds":[1,1,6,6],"labels":[{"text":"S","bounds":[2,2,3]}]}""", true)]
    [InlineData("""{"bounds":[1,1,6,6],"labels":[{"text":"S","bounds":[-1,2,3,3]}]}""", true)]
    [InlineData("""{"bounds":[1,1,6,6],"labels":[{"text":"S","bounds":[2,2,9,3]}]}""", true)]
    [InlineData("""{"bounds":[1,1,6,6],"labels":[{"text":"S","bounds":[2,2,3,9]}]}""", true)]
    [InlineData("""{"bounds":[1,1,6,6],"labels":[{"text":"S","bounds":[2,2,2,3]}]}""", true)]
    [InlineData("""{"bounds":[1,1,6,6],"labels":[{"text":"S","bounds":[2,3,3,2]}]}""", true)]
    [InlineData("""{"bounds":[1,1,6,6],"labels":[{"text":"S","bounds":[2,2.5,3,3]}]}""", true)]
    public async Task RejectsMalformedRegionAndLabelInventoriesAtEitherStage(string region, bool invalidCoordinates)
    {
        await AssertMalformedRegionsAsync("[" + region + "]", invalidCoordinates);
    }

    [Fact]
    public async Task RejectsMoreThanEightRegionsAtEitherStage()
    {
        var regions = "[" + string.Join(",", Enumerable.Repeat("""{"bounds":[1,1,2,2],"labels":[]}""", 9)) + "]";
        await AssertMalformedRegionsAsync(regions);
    }

    [Fact]
    public async Task LimitsTotalLabelInventoryAcrossRegionsRatherThanPerRegion()
    {
        var firstLabels = string.Join(",", Enumerable.Repeat("""{"text":"S","bounds":[1,1,2,2]}""", 65));
        var secondLabels = string.Join(",", Enumerable.Repeat("""{"text":"T","bounds":[5,5,6,6]}""", 65));
        await AssertMalformedRegionsAsync($$"""[{"bounds":[1,1,3,3],"labels":[{{firstLabels}}]},{"bounds":[5,5,7,7],"labels":[{{secondLabels}}]}]""");
    }

    [Fact]
    public async Task RejectsLabelTextLongerThanEightyCharactersAtEitherStage()
    {
        var text = new string('S', 81);
        await AssertMalformedRegionsAsync($$"""[{"bounds":[1,1,6,6],"labels":[{"text":"{{text}}","bounds":[2,2,3,3]}]}]""");
    }

    private static async Task AssertMalformedRegionsAsync(string regions, bool invalidCoordinates = false)
    {
        await AssertFailureAsync($$"""{"status":"figures","regions":{{regions}}}""", null, 502,
            invalidCoordinates ? "invalid_coordinates" : "invalid_locator_response");
        await AssertFailureAsync("""{"status":"figures","regions":[{"bounds":[1,1,7,7],"labels":[]}]}""",
            $$"""{"status":"verified","reason":"none","regions":{{regions}}}""", 502,
            invalidCoordinates ? "invalid_coordinates" : "invalid_review_response");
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
