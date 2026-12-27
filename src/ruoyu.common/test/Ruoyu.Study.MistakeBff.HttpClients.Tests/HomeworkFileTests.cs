using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ruoyu.Study.MistakeBff.HttpClients.Tests;

public sealed class HomeworkFileTests
{
    private sealed class DirectContent(Stream destination) : HttpContent
    {
        public bool Disposed { get; private set; }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            Assert.Same(destination, stream);
            return stream.WriteAsync(new byte[] { 1, 2, 3 }).AsTask();
        }

        protected override bool TryComputeLength(out long length) { length = 3; return true; }
        protected override void Dispose(bool disposing) { Disposed = true; base.Dispose(disposing); }
    }

    private sealed class Upstream(HttpResponseMessage reply) : HttpMessageHandler, IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(this, false) { BaseAddress = new Uri("http://localhost/") };

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.Method == HttpMethod.Post)
                Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            return Task.FromResult(reply);
        }
    }

    [Theory]
    [InlineData("worksheet", "application/pdf", 200, 200)]
    [InlineData("worksheet", "text/html", 200, 502)]
    [InlineData("worksheet", "application/json", 403, 403)]
    [InlineData("annotation", "image/jpeg", 200, 200)]
    [InlineData("annotation", "image/jpeg", 403, 404)]
    [InlineData("photo", "image/jpeg", 200, 200)]
    [InlineData("photo", "application/json", 409, 409)]
    [InlineData("file", "application/pdf", 200, 200)]
    [InlineData("file", "application/json", 500, 502)]
    public async Task AuthorizedFilesCopyDirectlyToTheResponseAndDisposeUpstream(
        string operation, string media, int status, int expected)
    {
        var context = new DefaultHttpContext();
        using var output = new MemoryStream();
        context.Response.Body = output;
        var content = new DirectContent(output);
        content.Headers.ContentType = new(media);
        using var upstream = new Upstream(new HttpResponseMessage((HttpStatusCode)status) { Content = content });
        using var http = upstream.CreateClient("Student");
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Repractice:PortalKey"] = new string('k', 32)
        }).Build();
        var action = operation switch
        {
            "worksheet" => HomeworkFileResult.Worksheet(upstream, "worksheet"),
            "annotation" => new StudentHttpClient(http, NullLogger<StudentHttpClient>.Instance).HomeworkImage("uploaded.jpg"),
            _ => await new PracticeProxy(upstream, config).ForwardAsync(operation, "student", "account", false,
                [1], JsonSerializer.SerializeToElement(new { }), default)
        };
        await action.ExecuteResultAsync(new ActionContext { HttpContext = context });
        Assert.Equal(expected, context.Response.StatusCode);
        Assert.True(content.Disposed);
        Assert.Equal("private, no-store", context.Response.Headers.CacheControl.ToString());
        if (expected is 200 or 409)
        {
            Assert.Equal(media, context.Response.ContentType);
            Assert.Equal(new byte[] { 1, 2, 3 }, output.ToArray());
        }
        else Assert.Empty(output.ToArray());
    }
}
