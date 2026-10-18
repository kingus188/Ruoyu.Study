using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ruoyu.Study.MistakeBff.HttpClients.Tests;

public sealed class StudentUploadRecordLookupTests
{
    private const string Id = "cd77af7b-8d0e-449c-9078-c18fb45d0bd7";
    private const string Canary = "synthetic-private-url-canary";

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task AcceptsMatchingGuidRegardlessOfSpellingAsync(int status)
    {
        using var handler = new Handler((request, _) =>
        {
            request.RequestUri!.AbsolutePath.Should().Be($"/api/students/student%2Fone%3Fprivate/uploads/{Id.ToUpperInvariant()}");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { success = true, data = new { id = Id, status } })
            });
        });
        using var http = Http(handler);
        var record = await Client(http).GetUploadRecordStrictAsync("student/one?private", Id.ToUpperInvariant());
        record!.Id.Should().Be(Id);
        record.Status.Should().Be(status);
        handler.Calls.Should().Be(1);
    }

    [Fact]
    public async Task Only404MeansMissingAndPathSegmentsAreEscapedAsync()
    {
        using var handler = new Handler((request, _) =>
        {
            request.RequestUri!.AbsolutePath.Should().Be("/api/students/student%2Fone/uploads/record%2Ftwo%3Fthree");
            return Task.FromResult(Response(404, Canary));
        });
        using var http = Http(handler);
        (await Client(http).GetUploadRecordStrictAsync("student/one", "record/two?three")).Should().BeNull();
        handler.Calls.Should().Be(1);
    }

    [Theory]
    [InlineData(200, "")]
    [InlineData(200, "{")]
    [InlineData(200, "null")]
    [InlineData(200, "{}")]
    [InlineData(200, "{\"success\":false,\"data\":{}}")]
    [InlineData(200, "{\"success\":true}")]
    [InlineData(200, "{\"success\":true,\"data\":null}")]
    [InlineData(200, "{\"success\":true,\"data\":{}}")]
    [InlineData(200, "{\"success\":true,\"data\":{\"id\":\"invalid\",\"status\":1}}")]
    [InlineData(200, "{\"success\":true,\"data\":{\"id\":\"cd77af7b-8d0e-449c-9078-c18fb45d0bd8\",\"status\":1}}")]
    [InlineData(200, "{\"success\":true,\"data\":{\"id\":\"cd77af7b-8d0e-449c-9078-c18fb45d0bd7\",\"status\":6}}")]
    [InlineData(200, "{\"success\":true,\"data\":{\"id\":\"cd77af7b-8d0e-449c-9078-c18fb45d0bd7\"}}")]
    [InlineData(200, "{\"success\":true,\"data\":{\"id\":5,\"status\":1}}")]
    [InlineData(401, Canary)]
    [InlineData(403, Canary)]
    [InlineData(429, Canary)]
    [InlineData(500, Canary)]
    [InlineData(502, Canary)]
    [InlineData(503, Canary)]
    [InlineData(302, Canary)]
    [InlineData(204, "")]
    public async Task UntrustworthyResponsesFailSafelyWithoutRetryAsync(int status, string body)
    {
        using var handler = new Handler((_, _) => Task.FromResult(Response(status, body)));
        using var http = Http(handler);
        var failure = await Assert.ThrowsAsync<UploadRecordLookupException>(() => Client(http).GetUploadRecordStrictAsync("student", Id));
        failure.InnerException.Should().BeNull();
        failure.ToString().Should().NotContain(Canary);
        handler.Calls.Should().Be(1);
    }

    [Fact]
    public async Task InvalidResponseEncodingFailsSafelyAsync()
    {
        using var handler = new Handler((_, _) =>
        {
            var response = Response(200, "{}");
            response.Content.Headers.ContentType!.CharSet = Canary;
            return Task.FromResult(response);
        });
        using var http = Http(handler);
        var failure = await Assert.ThrowsAsync<UploadRecordLookupException>(() => Client(http).GetUploadRecordStrictAsync("student", Id));
        failure.ToString().Should().NotContain(Canary);
        failure.InnerException.Should().BeNull();
        handler.Calls.Should().Be(1);
    }

    [Theory]
    [InlineData("transport")]
    [InlineData("timeout")]
    [InlineData("read")]
    public async Task TransportAndTimeoutDoNotProveAbsenceAsync(string kind)
    {
        using var handler = new Handler((_, _) => throw (kind switch
        {
            "timeout" => new OperationCanceledException(Canary, new Exception(Canary)),
            "read" => new IOException(Canary, new Exception(Canary)),
            _ => new HttpRequestException(Canary, new Exception(Canary))
        }));
        using var http = Http(handler);
        var failure = await Assert.ThrowsAsync<UploadRecordLookupException>(() => Client(http).GetUploadRecordStrictAsync("student", Id));
        failure.ToString().Should().NotContain(Canary);
        failure.InnerException.Should().BeNull();
        handler.Calls.Should().Be(1);
    }

    [Theory]
    [InlineData("before")]
    [InlineData("send")]
    [InlineData("read")]
    public async Task CallerCancellationPropagatesAsync(string phase)
    {
        using var caller = new CancellationTokenSource();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new Handler(async (_, ct) =>
        {
            if (phase == "send")
            {
                entered.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new BlockedContent(entered) };
        });
        using var http = Http(handler);
        if (phase == "before") caller.Cancel();
        var task = Client(http).GetUploadRecordStrictAsync("student", Id, caller.Token);
        if (phase != "before")
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            caller.Cancel();
        }
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        failure.CancellationToken.Should().Be(caller.Token);
        failure.InnerException.Should().BeNull();
        handler.Calls.Should().Be(phase == "before" ? 0 : 1);
    }

    [Fact]
    public async Task RegisteredStrictTransportDoesNotLogUrlsOrBodiesAsync()
    {
        var logs = new CaptureLogger();
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Trace).AddProvider(logs));
        services.AddStudentHttpClient("https://fixture.invalid");
        services.AddHttpClient("StudentUploadRecordLookup").ConfigurePrimaryHttpMessageHandler(() =>
            new Handler((_, _) => Task.FromResult(Response(503, Canary))));
        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IStudentHttpClient>();
        await Assert.ThrowsAsync<UploadRecordLookupException>(() => client.GetUploadRecordStrictAsync(Canary, Id));
        logs.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task RegisteredStrictTransportRejectsRedirectInsteadOfFollowingItTo404Async()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var server = Task.Run(async () =>
        {
            using var connection = await listener.AcceptTcpClientAsync();
            using var stream = connection.GetStream();
            using var reader = new StreamReader(stream, leaveOpen: true);
            while (!string.IsNullOrEmpty(await reader.ReadLineAsync())) { }
            var bytes = Encoding.ASCII.GetBytes($"HTTP/1.1 302 Found\r\nLocation: http://127.0.0.1:{port}/missing\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(bytes);
        });
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddStudentHttpClient($"http://127.0.0.1:{port}");
        services.AddHttpClient("StudentUploadRecordLookup").ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(1));
        using var provider = services.BuildServiceProvider();
        await Assert.ThrowsAsync<UploadRecordLookupException>(() => provider.GetRequiredService<IStudentHttpClient>()
            .GetUploadRecordStrictAsync("student", Id));
        await server.WaitAsync(TimeSpan.FromSeconds(5));
        listener.Pending().Should().BeFalse("a redirect must not trigger a second request or establish absence");
    }

    private static HttpClient Http(Handler handler) => new(handler) { BaseAddress = new Uri("https://fixture.invalid") };
    private static StudentHttpClient Client(HttpClient http) => new(http, NullLogger<StudentHttpClient>.Instance);
    private static HttpResponseMessage Response(int status, string body) => new((HttpStatusCode)status)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json")
    };

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            return send(request, ct);
        }
    }

    private sealed class BlockedContent(TaskCompletionSource entered) : HttpContent
    {
        protected override bool TryComputeLength(out long length) { length = 0; return false; }
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            SerializeToStreamAsync(stream, context, CancellationToken.None);
        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken ct)
        {
            entered.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        }
    }
    private sealed class CaptureLogger : ILogger, ILoggerProvider
    {
        public List<string> Entries { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add(formatter(state, exception));
        public ILogger CreateLogger(string categoryName) => this;
        public void Dispose() { }
    }

}
