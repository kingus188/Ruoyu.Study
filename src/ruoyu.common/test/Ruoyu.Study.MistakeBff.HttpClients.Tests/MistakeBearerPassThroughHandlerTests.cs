using System.Net;
using System.Net.Sockets;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.MistakeBff.HttpClients;

namespace Ruoyu.Study.MistakeBff.HttpClients.Tests;

/// <summary>
/// IKJEIC caller token pass-through tests: the shared Mistake client forwards
/// the portal's current inbound Authorization Bearer header verbatim, adds no
/// header when the upstream request has none, and never forwards non-Bearer
/// schemes or background calls without an HTTP context.
/// </summary>
public sealed class MistakeBearerPassThroughHandlerTests
{
    private const string TestBearer = "Bearer test-access-token-ikjeic";

    [Fact]
    public async Task Handler_ForwardsBearerFromCurrentUpstreamRequestAsync()
    {
        var handler = CreateHandler(context =>
        {
            context.Request.Headers.Authorization = TestBearer;
        });

        using var request = new HttpRequestMessage(HttpMethod.Get, "http://127.0.0.1:1/api/mistakes");
        await SendThroughHandlerAsync(handler, request);

        request.Headers.Authorization?.Parameter.Should().Be("test-access-token-ikjeic");
        request.Headers.Authorization?.Scheme.Should().Be("Bearer");
    }

    [Fact]
    public async Task Handler_AddsNoHeaderWithoutUpstreamAuthorizationAsync()
    {
        var handler = CreateHandler();

        using var request = new HttpRequestMessage(HttpMethod.Get, "http://127.0.0.1:1/api/mistakes");
        await SendThroughHandlerAsync(handler, request);

        request.Headers.Authorization.Should().BeNull();
    }

    [Theory]
    [InlineData("Basic dXNlcjpwYXNz")]
    [InlineData("Bearer")]
    [InlineData("bearer-relative-garbage")]
    public async Task Handler_DoesNotForwardNonBearerSchemesAsync(string header)
    {
        var handler = CreateHandler(context =>
        {
            context.Request.Headers.Authorization = header;
        });

        using var request = new HttpRequestMessage(HttpMethod.Get, "http://127.0.0.1:1/api/mistakes");
        await SendThroughHandlerAsync(handler, request);

        request.Headers.Authorization.Should().BeNull();
    }

    [Fact]
    public async Task Handler_AddsNoHeaderForBackgroundCallsWithoutHttpContextAsync()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IHttpContextAccessor>(new HttpContextAccessor());
        var provider = services.BuildServiceProvider();
        // No HttpContext assigned: a worker/background call.
        var handler = new MistakeBearerPassThroughHandler(
            provider.GetRequiredService<IHttpContextAccessor>())
        {
            InnerHandler = new StubOKHandler(),
        };

        using var request = new HttpRequestMessage(HttpMethod.Get, "http://127.0.0.1:1/api/mistakes");
        await SendThroughHandlerAsync(handler, request);

        request.Headers.Authorization.Should().BeNull();
    }

    [Fact]
    public async Task AddMistakeHttpClient_SendsUpstreamBearerToMistakeOnTheWireAsync()
    {
        await using var probe = new RecordingHttpProbe();
        using var provider = BuildProvider(probe.BaseAddress);
        var accessor = provider.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = CreateContext(TestBearer);

        var client = provider.GetRequiredService<IMistakeHttpClient>();
        await client.GetMistakeItemAsync("00000000-0000-0000-0000-000000000001");

        var head = await probe.RequestHeadAsync();
        head.Should().Contain("Authorization: Bearer test-access-token-ikjeic");
    }

    [Fact]
    public async Task AddMistakeHttpClient_SendsNoAuthorizationHeaderWithoutUpstreamTokenAsync()
    {
        await using var probe = new RecordingHttpProbe();
        using var provider = BuildProvider(probe.BaseAddress);
        var accessor = provider.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = CreateContext(null);

        var client = provider.GetRequiredService<IMistakeHttpClient>();
        await client.GetMistakeItemAsync("00000000-0000-0000-0000-000000000001");

        var head = await probe.RequestHeadAsync();
        head.Should().NotContain("Authorization");
        head.Should().StartWith("GET /api/mistakes/");
    }

    private static ServiceProvider BuildProvider(string baseAddress)
    {
        var services = new ServiceCollection();
        services.AddMistakeHttpClient(baseAddress);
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

    private static MistakeBearerPassThroughHandler CreateHandler(
        Action<DefaultHttpContext>? configureContext = null)
    {
        var accessor = new HttpContextAccessor();
        var context = new DefaultHttpContext();
        configureContext?.Invoke(context);
        accessor.HttpContext = context;
        return new MistakeBearerPassThroughHandler(accessor)
        {
            InnerHandler = new StubOKHandler(),
        };
    }

    /// <summary>Sends the request through the handler under test via an HttpClient.</summary>
    private static async Task SendThroughHandlerAsync(
        MistakeBearerPassThroughHandler handler, HttpRequestMessage request)
    {
        using var client = new HttpClient(handler);
        using var response = await client.SendAsync(request);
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
