using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Net.Http.Json;
using ImageMagick;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Hosting;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace WebApi.Tests;

[Collection("AI Tutor environment")]
public sealed class MistakeImageBoundaryTests
{
    private const string Student = "11111111-1111-4111-8111-111111111111";
    private const string Item = "22222222-2222-4222-8222-222222222222";
    private const string Path = "mistakes/extractions/0123456789abcdef0123456789abcdef/versions/fedcba9876543210fedcba9876543210/crop.png";
    private static AiTutorFactory Factory()
    {
        var factory = new AiTutorFactory();
        factory.Students.Add(new StudentInfo { Id = Student });
        factory.Mistakes.Setup(m => m.GetMistakeItemAsync(Item, It.IsAny<CancellationToken>())).ReturnsAsync(new MistakeItemDto {
            Id = Item, StudentId = Student, Subject = 2, ReviewStatus = MistakeReviewStatus.Confirmed, CreatedAt = "2026-11-18T00:00:00Z",
            SourceKind = MistakeSourceKind.Extraction,
            Content = new() { Statement = "statement-canary" },
            SourceRegions = [new() { SourceImagePath = Path }] });
        factory.Emenda.Setup(e => e.ReadMistakeImageAsync(Guid.Parse(Item), 0, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Ruoyu.Study.MistakeBff.HttpClients.Emenda.EmendaImage([255, 216, 255, 217], "image/jpeg"));
        factory.Images.Respond = (request, _) => {
            Assert.Null(request.Headers.Authorization);
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([255, 216, 255, 217]) };
            response.Content.Headers.ContentType = new("image/jpeg"); return Task.FromResult(response);
        };
        return factory;
    }

    [Fact]
    public async Task PrintFigureRequiresAuthenticationAndOwnershipBeforeReadingSource()
    {
        using var f = Factory(); using var client = f.CreateClient();
        var route = $"/api/mistake/{Item}/images/0/print-figures?studentId={Student}&size=medium";
        using var anonymous = await client.PostAsync(route, null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Empty(f.Emenda.Invocations);
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        using var foreign = await client.PostAsync($"/api/mistake/{Item}/images/0/print-figures?studentId=other&size=medium", null);
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
        Assert.Empty(f.Emenda.Invocations);
        using var unavailable = await client.PostAsync(route, null);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        Assert.Equal("no-store", unavailable.Headers.CacheControl?.ToString());
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, null)]
    [InlineData(false, "locator_uncertain")]
    [InlineData(false, "review_uncertain")]
    [InlineData(true, "review_uncertain")]
    [InlineData(true, "review_clipped_content")]
    [InlineData(true, "review_evidence_outside_crop")]
    public async Task PrintFiguresUseAuthorizedSourceWithoutChangingOriginalAndRecheckRevokedAccess(bool figures, string? reason)
    {
        using var f = Factory();
        var settings = new Dictionary<string, string?>
        {
            ["WorksheetPrint:BaseUrl"] = "https://provider.invalid/v1",
            ["WorksheetPrint:ApiKey"] = "test-only-key",
            ["WorksheetPrint:VisionModel"] = "locator-model",
        };
        using var source = new MagickImage(MagickColors.Green, 8, 8);
        var png = source.ToByteArray(MagickFormat.Png);
        f.Emenda.Setup(e => e.ReadMistakeImageAsync(Guid.Parse(Item), 0, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Ruoyu.Study.MistakeBff.HttpClients.Emenda.EmendaImage(png, "image/png"));
        var providerCalls = 0;
        f.Images.Respond = (request, _) =>
        {
            Assert.Equal("https://provider.invalid/v1/chat/completions", request.RequestUri!.ToString());
            Assert.Equal("test-only-key", request.Headers.Authorization?.Parameter);
            const string regions = """[{"bounds":[0,0,4,4],"labels":[]},{"bounds":[4,4,8,8],"labels":[]}]""";
            var verdict = reason switch
            {
                "review_uncertain" => """{"status":"uncertain","reason":"uncertain","regions":[]}""",
                "review_clipped_content" => """{"status":"uncertain","reason":"clipped_content","regions":[]}""",
                "review_evidence_outside_crop" => """{"status":"verified","reason":"none","regions":[{"bounds":[0,0,5,4],"labels":[]},{"bounds":[4,4,8,8],"labels":[]}]}""",
                _ => $$"""{"status":"verified","reason":"none","regions":{{(figures ? regions : "[]")}}}""",
            };
            var content = providerCalls++ == 0
                ? (reason == "locator_uncertain" ? """{"status":"uncertain","regions":[]}"""
                    : figures ? $$"""{"status":"figures","regions":{{regions}}}""" : """{"status":"none","regions":[]}""")
                : verdict;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { provider_canary = "provider-payload-canary", choices = new[] { new { finish_reason = "stop", message = new { content } } } }),
            });
        };
        using var host = f.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(settings));
            builder.ConfigureTestServices(services =>
                services.AddHttpClient<WorksheetPrintImageClient>().ConfigurePrimaryHttpMessageHandler(() => f.Images));
        });
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        var route = $"/api/mistake/{Item}/images/0";
        foreach (var retired in new[] { "print", "print-figure" })
        {
            using var oldRoute = await client.PostAsync(route + $"/{retired}?studentId={Student}&size=medium", null);
            Assert.Equal(HttpStatusCode.NotFound, oldRoute.StatusCode);
        }
        using var copy = await client.PostAsync(route + $"/print-figures?studentId={Student}&size=medium", null);
        Assert.Equal(reason is not null ? HttpStatusCode.UnprocessableEntity : figures ? HttpStatusCode.OK : HttpStatusCode.NoContent, copy.StatusCode);
        Assert.Equal("no-store", copy.Headers.CacheControl?.ToString());
        var bytes = await copy.Content.ReadAsByteArrayAsync();
        if (reason is not null)
        {
            var body = System.Text.Encoding.UTF8.GetString(bytes);
            Assert.DoesNotContain("figures", body);
            Assert.DoesNotContain(reason, body);
            var warning = Assert.Single(f.Logs.Messages.Where(message => message.StartsWith("Worksheet print image unavailable.", StringComparison.Ordinal)));
            Assert.Contains(reason, warning);
            Assert.Contains("422", warning);
            foreach (var canary in new[] { "statement-canary", "provider-payload-canary", "test-only-key", Item, Student, Path, Convert.ToBase64String(png), "WorksheetPrintImageClient+Failure" })
            {
                Assert.DoesNotContain(canary, body);
                Assert.DoesNotContain(canary, warning);
            }
        }
        else if (figures)
        {
            Assert.Equal("application/json", copy.Content.Headers.ContentType?.MediaType);
            using var body = JsonDocument.Parse(bytes);
            var crops = body.RootElement.GetProperty("figures");
            Assert.Equal(2, crops.GetArrayLength());
            foreach (var image in crops.EnumerateArray())
            {
                using var crop = new MagickImage(image.GetBytesFromBase64());
                Assert.Equal(4u, crop.Width);
                Assert.Equal(4u, crop.Height);
            }
        }
        else Assert.Empty(bytes);
        using var original = await client.GetAsync(route + $"?studentId={Student}");
        Assert.Equal(png, await original.Content.ReadAsByteArrayAsync());
        f.Students.Clear();
        using var revoked = await client.PostAsync(route + $"/print-figures?studentId={Student}&size=medium", null);
        Assert.Equal(HttpStatusCode.Forbidden, revoked.StatusCode);
        Assert.Equal(reason == "locator_uncertain" ? 1 : 2, f.Images.Calls.Count);
    }

    [Fact]
    public async Task OwnedBytesReauthorizeEveryReadAndDoNotExposeSignedUrlAfterUnlink()
    {
        using var f = Factory(); using var client = f.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        var route = $"/api/mistake/{Item}/images/0?studentId={Student.ToUpperInvariant()}";
        using var owned = await client.GetAsync(route);
        Assert.Equal(HttpStatusCode.OK, owned.StatusCode);
        Assert.Equal("image/jpeg", owned.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-store", owned.Headers.CacheControl?.ToString());
        Assert.Null(owned.Headers.Location);
        Assert.Equal(new byte[] { 255, 216, 255, 217 }, await owned.Content.ReadAsByteArrayAsync());
        f.Students.Clear();
        using var revoked = await client.GetAsync(route);
        Assert.Equal(HttpStatusCode.Forbidden, revoked.StatusCode);
        // Bytes come from Emenda's per-mistake read; no storage URL is signed or fetched by the portal.
        Assert.Empty(f.Images.Calls);
        f.Mistakes.Verify(m => m.GetPresignedUrlAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
        f.Emenda.Verify(e => e.ReadMistakeImageAsync(Guid.Parse(Item), 0, "full", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("small", "small")]
    [InlineData("THUMBNAIL", "thumbnail")]
    [InlineData("large", "full")]
    public async Task DisplaySizesAreForwardedAfterTheSameOwnershipCheck(string requested, string forwarded)
    {
        using var f = Factory(); using var client = f.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        using var owned = await client.GetAsync($"/api/mistake/{Item}/images/0?studentId={Student}&size={requested}");
        Assert.Equal(HttpStatusCode.OK, owned.StatusCode);
        f.Emenda.Verify(e => e.ReadMistakeImageAsync(Guid.Parse(Item), 0, forwarded, It.IsAny<CancellationToken>()), Times.Once);
        using var unknown = await client.GetAsync($"/api/mistake/{Item}/images/0?studentId={Student}&size=huge");
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        using var foreign = await client.GetAsync($"/api/mistake/{Item}/images/0?studentId=other&size=small");
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
        f.Emenda.Verify(e => e.ReadMistakeImageAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("mistakes/conversation/caller/image.jpg")]
    [InlineData("mistakes//conversation/caller/image.jpg")]
    [InlineData("mistakes\\conversation\\caller\\image.jpg")]
    [InlineData("mistakes%2Fconversation%2Fcaller%2Fimage.jpg")]
    [InlineData("MISTAKES/CONVERSATION/caller/image_small.jpg")]
    public async Task AnonymousSigningRejectsNormalizedConversationNamespace(string path)
    {
        using var f = Factory(); using var client = f.CreateClient();
        using var response = await client.GetAsync("/api/image?path=" + Uri.EscapeDataString(path));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(f.Mistakes.Invocations); Assert.Empty(f.Images.Calls);
    }

    [Fact]
    public async Task SourceReturnsOnlyExactOwnedByteRouteAndForeignSelectionCannotReadIt()
    {
        using var f = Factory(); using var client = f.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        using var source = await client.GetAsync($"/api/ai-tutor/tutoring/mistakes/{Item}?studentId={Student}");
        Assert.Equal(HttpStatusCode.OK, source.StatusCode);
        using var json = JsonDocument.Parse(await source.Content.ReadAsStringAsync());
        var route = Assert.Single(json.RootElement.GetProperty("imageUrls").EnumerateArray()).GetString();
        var original = $"/api/mistake/{Item}/images/0?studentId={Student}";
        Assert.Equal(original + "&size=small", route);
        Assert.Equal(original + "&size=thumbnail", json.RootElement.GetProperty("thumbnailUrls")[0].GetString());
        Assert.Equal(original + "&size=medium", json.RootElement.GetProperty("fullscreenUrls")[0].GetString());
        Assert.Equal(original, json.RootElement.GetProperty("originalUrls")[0].GetString());
        Assert.DoesNotContain(Path, await source.Content.ReadAsStringAsync());
        using var denied = await client.GetAsync($"/api/mistake/{Item}/images/0?studentId=other");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode); Assert.Empty(f.Images.Calls);
        client.DefaultRequestHeaders.Authorization = null;
        using var anonymous = await client.GetAsync(route);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }
}
