using System.Net;
using System.Net.Sockets;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.MistakeBff.HttpClients;

namespace Ruoyu.Study.MistakeBff.HttpClients.Tests;

/// <summary>
/// Emenda product credential tests: the shared Mistake client attaches
/// X-Emenda-Api-Key when a key is configured, attaches no header when the key
/// is empty (legacy in-repo Mistake service compatibility), and can carry the
/// product credential alongside the legacy Bearer pass-through during the
/// transition window.
/// </summary>
public sealed class MistakeApiKeyHandlerTests
{
    private const string TestApiKey = "emenda-test-caller-key";

    [Fact]
    public async Task Handler_AttachesApiKeyHeaderWhenConfiguredAsync()
    {
        using var request = await SendThroughHandlerAsync(TestApiKey);

        request.Headers.TryGetValues(MistakeApiKeyHandler.HeaderName, out var values).Should().BeTrue();
        values.Should().ContainSingle().Which.Should().Be(TestApiKey);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Handler_AttachesNoHeaderForBlankKeyAsync(string apiKey)
    {
        using var request = await SendThroughHandlerAsync(apiKey);

        request.Headers.Contains(MistakeApiKeyHandler.HeaderName).Should().BeFalse();
    }

    [Fact]
    public async Task AddMistakeHttpClient_SendsApiKeyOnTheWireAsync()
    {
        await using var probe = new RecordingHttpProbe();
        using var provider = BuildProvider(probe.BaseAddress, TestApiKey);

        var client = provider.GetRequiredService<IMistakeHttpClient>();
        await client.GetMistakeItemAsync("00000000-0000-0000-0000-000000000001");

        var head = await probe.RequestHeadAsync();
        head.Should().Contain($"{MistakeApiKeyHandler.HeaderName}: {TestApiKey}");
    }

    [Fact]
    public async Task AddMistakeHttpClient_WithoutApiKeySendsNoCredentialHeaderAsync()
    {
        await using var probe = new RecordingHttpProbe();
        using var provider = BuildProvider(probe.BaseAddress, apiKey: null);

        var client = provider.GetRequiredService<IMistakeHttpClient>();
        await client.GetMistakeItemAsync("00000000-0000-0000-0000-000000000001");

        var head = await probe.RequestHeadAsync();
        head.Should().NotContain(MistakeApiKeyHandler.HeaderName);
    }

    [Fact]
    public async Task AddMistakeHttpClient_SendsApiKeyAlongsideBearerPassThroughAsync()
    {
        await using var probe = new RecordingHttpProbe();
        using var provider = BuildProvider(probe.BaseAddress, TestApiKey);
        var accessor = provider.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = CreateContext("Bearer test-access-token-ikjeic");

        var client = provider.GetRequiredService<IMistakeHttpClient>();
        await client.GetMistakeItemAsync("00000000-0000-0000-0000-000000000001");

        var head = await probe.RequestHeadAsync();
        head.Should().Contain("Authorization: Bearer test-access-token-ikjeic");
        head.Should().Contain($"{MistakeApiKeyHandler.HeaderName}: {TestApiKey}");
    }

    [Fact]
    public void AddMistakeApiKey_WithBlankKeyLeavesPipelineUntouched()
    {
        var services = new ServiceCollection();
        var builder = services.AddHttpClient("MistakeConsole");

        builder.AddMistakeApiKey(" ").Should().BeSameAs(builder);
    }

    private static ServiceProvider BuildProvider(string baseAddress, string? apiKey)
    {
        var services = new ServiceCollection();
        services.AddMistakeHttpClient(baseAddress, apiKey);
        services.AddLogging();
        return services.BuildServiceProvider();
    }

    private static DefaultHttpContext CreateContext(string? authorization)
    {
        var context = new DefaultHttpContext();
        if (authorization is not null)
        {
            context.Request.Headers.Authorization = authorization;
        }
        return context;
    }

    private static async Task<HttpRequestMessage> SendThroughHandlerAsync(string apiKey)
    {
        var handler = new MistakeApiKeyHandler(apiKey)
        {
            InnerHandler = new StubOKHandler(),
        };
        var request = new HttpRequestMessage(HttpMethod.Get, "http://127.0.0.1:1/api/mistakes");
        using var client = new HttpClient(handler);
        using var response = await client.SendAsync(request);
        return request;
    }

    /// <summary>Terminal handler that completes without any network I/O.</summary>
    private sealed class StubOKHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }

    /// <summary>
    /// Single-request local HTTP probe: records the raw request head bytes
    /// (request line + headers) and answers HTTP 404 so the typed client can
    /// complete its envelope parsing.
    /// </summary>
    private sealed class RecordingHttpProbe : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly TaskCompletionSource<string> _head =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public RecordingHttpProbe()
        {
            _listener.Start();
            BaseAddress = $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}";
            _ = ServeAsync();
        }

        public string BaseAddress { get; }

        public Task<string> RequestHeadAsync() => _head.Task.WaitAsync(TimeSpan.FromSeconds(10));

        private async Task ServeAsync()
        {
            try
            {
                using var client = await _listener.AcceptTcpClientAsync();
                using var stream = client.GetStream();
                var builder = new StringBuilder();
                var buffer = new byte[4096];
                while (builder.ToString().Contains("\r\n\r\n") is false)
                {
                    var read = await stream.ReadAsync(buffer);
                    if (read == 0) break;
                    builder.Append(Encoding.ASCII.GetString(buffer, 0, read));
                }
                _head.TrySetResult(builder.ToString());
                var response = Encoding.ASCII.GetBytes(
                    "HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(response);
            }
            catch (Exception exception)
            {
                _head.TrySetException(exception);
            }
        }

        public async ValueTask DisposeAsync()
        {
            _listener.Stop();
            await Task.CompletedTask;
        }
    }
}
