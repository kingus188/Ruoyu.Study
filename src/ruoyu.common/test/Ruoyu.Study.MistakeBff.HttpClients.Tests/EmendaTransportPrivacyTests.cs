using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;

namespace Ruoyu.Study.MistakeBff.HttpClients.Tests;

public sealed class EmendaTransportPrivacyTests
{
    [Fact]
    public async Task RegisteredUploadTransportNeverLogsAssertionOrReturnsSignatureErrorDetails()
    {
        using var signing = new EmendaSigningFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["EmendaService:Enabled"] = "true", ["EmendaService:BaseUrl"] = $"http://127.0.0.1:{port}/",
            ["EmendaService:ApiKey"] = signing.Options.ApiKey,
            ["EmendaService:StudentAssertionPrivateKeyPath"] = signing.Path,
            ["EmendaService:StudentAssertionIssuer"] = signing.Options.StudentAssertionIssuer,
            ["EmendaService:StudentAssertionAudience"] = signing.Options.StudentAssertionAudience,
            ["EmendaService:CallerName"] = signing.Options.CallerName
        }).Build();
        var log = new LogCapture();
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddProvider(log).SetMinimumLevel(LogLevel.Trace));
        services.AddEmendaHttpClient(config);
        using var provider = services.BuildServiceProvider();
        const string body = "private-signature-validation-error";
        var serve = ReplyAsync(listener, $"HTTP/1.1 403 Forbidden\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n{body}", deadline.Token);
        using var bytes = new MemoryStream([137, 80, 78, 71, 13, 10, 26, 10]);
        var image = new FormFile(bytes, 0, bytes.Length, "images", "private.png") { Headers = new HeaderDictionary(), ContentType = "image/png" };
        var error = await Assert.ThrowsAsync<EmendaFailureException>(() => provider.GetRequiredService<IEmendaHttpClient>().UploadAsync("Opaque_Student-1", [image], deadline.Token));
        var wire = await serve;
        wire.Should().StartWith("POST /api/intake/extractions/images?start=manual HTTP/1.1");
        var header = wire.Split("\r\n").Single(line => line.StartsWith("X-Emenda-Student-Assertion: ", StringComparison.OrdinalIgnoreCase));
        var assertion = header[(header.IndexOf(':') + 1)..].Trim();
        signing.Verify(assertion, "Opaque_Student-1");
        error.ToString().Should().NotContain(assertion).And.NotContain(body).And.NotContain(signing.Path);
        log.Messages.Should().BeEmpty();
    }

    [Fact]
    public async Task RegisteredTransport_DoesNotRedirectOrLogCredentialUriOrStudent()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var destination = new TcpListener(IPAddress.Loopback, 0);
        using var origin = new TcpListener(IPAddress.Loopback, 0);
        destination.Start(); origin.Start();
        var destinationPort = ((IPEndPoint)destination.LocalEndpoint).Port;
        var originPort = ((IPEndPoint)origin.LocalEndpoint).Port;
        var configuration = Configuration($"http://127.0.0.1:{originPort}/");
        var log = new LogCapture();
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddProvider(log).SetMinimumLevel(LogLevel.Trace));
        services.AddHttpContextAccessor();
        services.AddEmendaHttpClient(configuration);
        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext();
        provider.GetRequiredService<IHttpContextAccessor>().HttpContext!.Request.Headers.Authorization = "Bearer browser-private-canary";
        provider.GetRequiredService<IHttpContextAccessor>().HttpContext!.Request.Headers.Cookie = "browser-private-cookie";
        var serve = ReplyAsync(origin, $"HTTP/1.1 302 Found\r\nLocation: http://127.0.0.1:{destinationPort}/private-location\r\nContent-Length: 0\r\nConnection: close\r\n\r\n", deadline.Token);
        var error = await Assert.ThrowsAsync<EmendaFailureException>(() => provider.GetRequiredService<IEmendaHttpClient>().ListJobsAsync("student-private-canary", 1, deadline.Token));
        var wire = await serve;
        error.StatusCode.Should().Be(502);
        destination.Pending().Should().BeFalse();
        wire.Should().Contain("X-Emenda-Api-Key: service-private-canary");
        wire.Should().NotContain("Authorization:").And.NotContain("Cookie:").And.NotContain("browser-private");
        log.Messages.Should().BeEmpty();
        error.ToString().Should().NotContain("student-private-canary").And.NotContain("private-location").And.NotContain("service-private-canary");
    }

    [Fact]
    public async Task RegisteredTransport_DoesNotRetainSetCookieBetweenRequests()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var services = new ServiceCollection(); services.AddEmendaHttpClient(Configuration($"http://127.0.0.1:{port}/"));
        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IEmendaHttpClient>();
        const string body = "{\"success\":true,\"data\":[]}";
        var first = ReplyAsync(listener, $"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nSet-Cookie: upstream-private-cookie=private; Path=/\r\nContent-Length: {Encoding.UTF8.GetByteCount(body)}\r\nConnection: close\r\n\r\n{body}", deadline.Token);
        (await client.ListJobsAsync("student", 1, deadline.Token)).Should().BeEmpty(); await first;
        var second = ReplyAsync(listener, $"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {Encoding.UTF8.GetByteCount(body)}\r\nConnection: close\r\n\r\n{body}", deadline.Token);
        (await client.ListJobsAsync("student", 2, deadline.Token)).Should().BeEmpty();
        (await second).Should().NotContain("Cookie:").And.NotContain("upstream-private-cookie");
    }

    [Fact]
    public async Task SendCancellation_PropagatesCallerCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        using var entered = new SemaphoreSlim(0);
        using var handler = new WaitingHandler(entered);
        using var http = new HttpClient(handler);
        var options = new EmendaServiceOptions { Enabled = true, BaseUrl = "http://emenda.invalid/", ApiKey = "key" };
        using var signer = new EmendaStudentAssertionSigner(options);
        var client = new EmendaHttpClient(http, options, signer);
        var request = client.ListJobsAsync("student", 1, cancellation.Token);
        await entered.WaitAsync(TimeSpan.FromSeconds(5)); cancellation.Cancel();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        error.CancellationToken.Should().Be(cancellation.Token);
    }

    [Fact]
    public async Task ResponseBodyCancellation_PropagatesCallerCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        using var entered = new SemaphoreSlim(0);
        using var handler = new BodyHandler(entered);
        using var http = new HttpClient(handler);
        var options = new EmendaServiceOptions { Enabled = true, BaseUrl = "http://emenda.invalid/", ApiKey = "key" };
        using var signer = new EmendaStudentAssertionSigner(options);
        var client = new EmendaHttpClient(http, options, signer);
        var request = client.ListJobsAsync("student", 1, cancellation.Token);
        await entered.WaitAsync(TimeSpan.FromSeconds(5)); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
    }

    private static IConfiguration Configuration(string url) => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["EmendaService:Enabled"] = "true", ["EmendaService:BaseUrl"] = url, ["EmendaService:ApiKey"] = "service-private-canary"
    }).Build();

    private static async Task<string> ReplyAsync(TcpListener listener, string response, CancellationToken ct)
    {
        using var client = await listener.AcceptTcpClientAsync(ct);
        await using var stream = client.GetStream();
        var bytes = new List<byte>(); var one = new byte[1];
        while (true)
        {
            if (await stream.ReadAsync(one, ct) == 0) throw new IOException("Request ended before headers.");
            bytes.Add(one[0]);
            if (bytes.Count > 65536) throw new IOException("Headers exceeded fixture bound.");
            if (bytes.Count >= 4 && bytes[^4] == 13 && bytes[^3] == 10 && bytes[^2] == 13 && bytes[^1] == 10) break;
        }
        await stream.WriteAsync(Encoding.UTF8.GetBytes(response), ct);
        return Encoding.UTF8.GetString(bytes.ToArray());
    }

    private sealed class WaitingHandler(SemaphoreSlim entered) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            entered.Release(); await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken); throw new InvalidOperationException("Unreachable.");
        }
    }

    private sealed class BodyHandler(SemaphoreSlim entered) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new WaitingStream(entered)) };
            response.Content.Headers.ContentType = new("application/json"); return Task.FromResult(response);
        }
    }

    private sealed class WaitingStream(SemaphoreSlim entered) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            entered.Release(); await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken); return 0;
        }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class LogCapture : ILoggerProvider
    {
        public ConcurrentQueue<string> Messages { get; } = new();
        public ILogger CreateLogger(string categoryName) => new CaptureLogger(Messages);
        public void Dispose() { }
        private sealed class CaptureLogger(ConcurrentQueue<string> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => messages.Enqueue(formatter(state, exception));
        }
    }
}
