using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using Ruoyu.Study.MistakeBff.HttpClients;
using Xunit;

namespace Ruoyu.Study.BoundaryTests;

public sealed class WorksheetPrintImageClientTests
{
    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jf1MAAAAASUVORK5CYII=");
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
        ["WorksheetPrint:Model"] = "gpt-image-2",
    }).Build();

    [Fact]
    public async Task UsesServerConfiguredProviderAndRequestsOnlyFigures()
    {
        using var handler = new Handler(async (request, ct) =>
        {
            Assert.Equal("https://provider.invalid/v1/images/edits", request.RequestUri!.ToString());
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("test-only-key", request.Headers.Authorization!.Parameter);
            var body = await request.Content!.ReadAsStringAsync(ct);
            Assert.Contains("Extract ONLY the necessary printed figures", body);
            Assert.Contains("Do not output a full question image", body);
            Assert.Contains("completely blank pure white", body);
            Assert.Contains("scales, dimensions, symbols, shading", body);
            Assert.Contains("Find angle ABC", body);
            Assert.Contains("gpt-image-2", body);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { data = new[] { new { b64_json = Convert.ToBase64String(Png) } } }),
            };
        });
        using var http = new HttpClient(handler);
        var bytes = await new WorksheetPrintImageClient(http, Settings()).CreateAsync(Png, "image/png", "Find angle ABC", default);
        Assert.Equal(Png, bytes);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task MissingConfigurationNeverContactsProvider()
    {
        using var handler = new Handler((_, _) => throw new InvalidOperationException());
        using var http = new HttpClient(handler);
        var failure = await Assert.ThrowsAsync<WorksheetPrintImageClient.Failure>(() =>
            new WorksheetPrintImageClient(http, new ConfigurationBuilder().Build()).CreateAsync(Png, "image/png", "", default));
        Assert.Equal(503, failure.StatusCode);
        Assert.Equal(0, handler.Calls);
    }

    [Theory]
    [InlineData("{\"data\":[{\"url\":\"https://other.invalid/private.png\"}]}")]
    [InlineData("{\"data\":[{\"b64_json\":\"not-base64\"}]}")]
    [InlineData("{\"data\":[{\"b64_json\":\"aGVsbG8=\"}]}")]
    public async Task InvalidOutputIsRejectedWithoutReadingAnyReturnedUrl(string body)
    {
        using var handler = new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) }));
        using var http = new HttpClient(handler);
        var failure = await Assert.ThrowsAsync<WorksheetPrintImageClient.Failure>(() =>
            new WorksheetPrintImageClient(http, Settings()).CreateAsync(Png, "image/png", "", default));
        Assert.Equal(502, failure.StatusCode);
        Assert.Equal(1, handler.Calls);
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
            new WorksheetPrintImageClient(http, Settings()).CreateAsync(Png, "image/png", "", default));
        Assert.Equal(429, failure.StatusCode);
        Assert.DoesNotContain("upstream-sensitive", failure.Message);
        Assert.Equal(1, handler.Calls);
    }
}
