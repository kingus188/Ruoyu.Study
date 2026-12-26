using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ruoyu.Study.MistakeBff.HttpClients.Tests;

public sealed class StageImageTests
{
    [Fact]
    public async Task MultipartForwardsOriginalStreamWithItsMediaTypeAsync()
    {
        using var input = new MemoryStream([1, 2, 3, 4]);
        using var http = new HttpClient(new Handler(input)) { BaseAddress = new Uri("http://localhost/") };
        var client = new StudentHttpClient(http, NullLogger<StudentHttpClient>.Instance);
        var result = await client.StageImageAsync(input, "image/png");
        Assert.True(result.Success);
        Assert.Equal("uploads/staging/id/upload.jpg", result.StagingPath);
    }

    private sealed class Handler(Stream input) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("/api/oss/stage-image", request.RequestUri!.AbsolutePath);
            var part = Assert.IsType<StreamContent>(Assert.Single(Assert.IsType<MultipartFormDataContent>(request.Content)));
            Assert.Equal("image/png", part.Headers.ContentType!.MediaType);
            Assert.Equal(0, input.Position);
            Assert.Equal(input.Length, part.Headers.ContentLength);
            await part.CopyToAsync(Stream.Null, ct);
            Assert.Equal(input.Length, input.Position);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { success = true, data = new { success = true, stagingPath = "uploads/staging/id/upload.jpg" } })
            };
        }
    }
}
