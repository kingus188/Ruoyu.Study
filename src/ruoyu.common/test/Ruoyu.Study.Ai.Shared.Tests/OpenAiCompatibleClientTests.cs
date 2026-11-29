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
    public void Constructor_SetsTimeoutFromOptions()
    {
        var options = DefaultOptions();
        options.TimeoutSeconds = 42;
        var client = new OpenAiCompatibleClient(new HttpClient(), options, Logger);

        client.HttpClient.Timeout.Should().Be(TimeSpan.FromSeconds(42));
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

    #endregion
}
