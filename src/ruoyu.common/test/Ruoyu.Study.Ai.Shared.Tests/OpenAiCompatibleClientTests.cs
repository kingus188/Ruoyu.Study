using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Ruoyu.Study.Common.Ai;
using Xunit;

namespace Ruoyu.Study.Ai.Shared.Tests;

public class OpenAiCompatibleClientTests
{
    private static readonly ILogger<OpenAiCompatibleClient> Logger = NullLogger<OpenAiCompatibleClient>.Instance;

    private static TestAiClientOptions DefaultOptions() => new()
    {
        ApiKey = "sk-test-key",
        BaseUrl = "https://api.example.com/v1",
        Model = "test-model",
        TimeoutSeconds = 30,
        MaxRetries = 2,
        RetryDelayMs = 100,
    };

    #region Constructor

    [Fact]
    public void Constructor_SetsBaseAddressWithTrailingSlash()
    {
        var options = DefaultOptions();
        options.BaseUrl = "https://api.example.com/v1";
        var client = new OpenAiCompatibleClient(new HttpClient(), options, Logger);

        client.HttpClient.BaseAddress.Should().Be(new Uri("https://api.example.com/v1/"));
    }

    [Fact]
    public void Constructor_SetsBearerAuthorization()
    {
        var options = DefaultOptions();
        var client = new OpenAiCompatibleClient(new HttpClient(), options, Logger);

        client.HttpClient.DefaultRequestHeaders.Authorization!.Scheme.Should().Be("Bearer");
        client.HttpClient.DefaultRequestHeaders.Authorization!.Parameter.Should().Be("sk-test-key");
    }

    [Fact]
    public void Constructor_NonStreaming_SetsFiniteTimeout()
    {
        var options = DefaultOptions();
        options.TimeoutSeconds = 42;
        var client = new OpenAiCompatibleClient(new HttpClient(), options, Logger);

        client.HttpClient.Timeout.Should().Be(TimeSpan.FromSeconds(42));
    }

    [Fact]
    public void Constructor_Streaming_SetsInfiniteTimeout()
    {
        var options = DefaultOptions();
        var client = new OpenAiCompatibleClient(new HttpClient(), options, Logger, streamIdleTimeoutSeconds: 30);

        client.HttpClient.Timeout.Should().Be(Timeout.InfiniteTimeSpan);
    }

    #endregion

    #region CallAsync

    [Fact]
    public async Task CallAsync_Success_ReturnsResponseBody()
    {
        var handler = new MockHttpMessageHandler(HttpStatusCode.OK, """{"choices":[{"message":{"content":"hello"}}]}""");
        var httpClient = new HttpClient(handler);
        var options = DefaultOptions();
        options.MaxRetries = 0; // no retry for faster test
        var client = new OpenAiCompatibleClient(httpClient, options, Logger);

        var result = await client.CallAsync(new { model = "test", messages = new object[0] }, CancellationToken.None);

        result.Should().Contain("hello");
        handler.CallCount.Should().Be(1);
    }

    [Fact]
    public async Task CallAsync_4xxClientError_ThrowsImmediatelyNoRetry()
    {
        var handler = new MockHttpMessageHandler(HttpStatusCode.BadRequest, "bad request");
        var httpClient = new HttpClient(handler);
        var options = DefaultOptions();
        options.MaxRetries = 2;
        var client = new OpenAiCompatibleClient(httpClient, options, Logger);

        var act = async () => await client.CallAsync(new { model = "test" }, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .Where(ex => ex.Message.Contains("400") || ex.Message.Contains("client error"));
        // Should NOT retry on 4xx
        handler.CallCount.Should().Be(1);
    }

    [Fact]
    public async Task CallAsync_5xxServerError_RetriesThenThrows()
    {
        var handler = new MockHttpMessageHandler(HttpStatusCode.InternalServerError, "server error");
        var httpClient = new HttpClient(handler);
        var options = DefaultOptions();
        options.MaxRetries = 2;
        options.RetryDelayMs = 10; // fast retry for test
        var client = new OpenAiCompatibleClient(httpClient, options, Logger);

        var act = async () => await client.CallAsync(new { model = "test" }, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        // Initial call + 2 retries = 3 total
        handler.CallCount.Should().Be(3);
    }

    #endregion

    #region CallStreamingAsync

    [Fact]
    public async Task CallStreamingAsync_WithoutSseReader_ThrowsInvalidOperationException()
    {
        var options = DefaultOptions();
        var client = new OpenAiCompatibleClient(new HttpClient(), options, Logger);

        var act = async () => await client.CallStreamingAsync(new { model = "test" }, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*CallStreamingAsync*streamIdleTimeoutSeconds*");
    }

    [Fact]
    public async Task CallStreamingAsync_Success_ReturnsAccumulatedContent()
    {
        var sse = "data: {\"choices\":[{\"delta\":{\"content\":\"Hello\"}}]}\n\n" +
                  "data: {\"choices\":[{\"delta\":{\"content\":\" World\"}}]}\n\n" +
                  "data: [DONE]\n\n";
        var handler = new MockStreamingHttpMessageHandler(sse);
        var httpClient = new HttpClient(handler);
        var options = DefaultOptions();
        options.MaxRetries = 1;
        options.RetryDelayMs = 10;
        var client = new OpenAiCompatibleClient(httpClient, options, Logger, streamIdleTimeoutSeconds: 30);

        var result = await client.CallStreamingAsync(new { model = "test" }, CancellationToken.None);

        result.Should().Be("Hello World");
    }

    [Fact]
    public async Task CallStreamingAsync_5xx_RetriesThenThrows()
    {
        var handler = new MockHttpMessageHandler(HttpStatusCode.InternalServerError, "error");
        var httpClient = new HttpClient(handler);
        var options = DefaultOptions();
        options.MaxRetries = 2;
        options.RetryDelayMs = 10;
        var client = new OpenAiCompatibleClient(httpClient, options, Logger, streamIdleTimeoutSeconds: 30);

        var act = async () => await client.CallStreamingAsync(new { model = "test" }, CancellationToken.None);

        // EnsureSuccessStatusCode throws HttpRequestException on 5xx; the last attempt is not caught
        // (catch condition `attempt < MaxRetries` is false), so the exception propagates directly.
        await act.Should().ThrowAsync<HttpRequestException>();
        handler.CallCount.Should().Be(2); // CallStreamingAsync starts at attempt 1, retries up to MaxRetries
    }

    #endregion

    #region Mock Handlers

    /// <summary>
    /// Mock HttpMessageHandler that returns a fixed status code and body for every request.
    /// </summary>
    private class MockHttpMessageHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _statusCode;
        private readonly string _responseBody;

        public int CallCount { get; private set; }

        public MockHttpMessageHandler(HttpStatusCode statusCode, string responseBody)
        {
            _statusCode = statusCode;
            _responseBody = responseBody;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            var response = new HttpResponseMessage(_statusCode)
            {
                Content = new StringContent(_responseBody, Encoding.UTF8, "application/json"),
            };
            return Task.FromResult(response);
        }
    }

    /// <summary>
    /// Mock HttpMessageHandler that returns a 200 with SSE body for streaming tests.
    /// </summary>
    private class MockStreamingHttpMessageHandler : HttpMessageHandler
    {
        private readonly string _sseBody;

        public int CallCount { get; private set; }

        public MockStreamingHttpMessageHandler(string sseBody)
        {
            _sseBody = sseBody;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            var bytes = Encoding.UTF8.GetBytes(_sseBody);
            var content = new ByteArrayContent(bytes);
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/event-stream");

            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
            return Task.FromResult(response);
        }
    }

    #endregion
}
