using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Ruoyu.Study.MistakeBff.HttpClients.Tests;

public sealed class MistakeFailureBoundaryTests
{
    private const string Canary = "synthetic-secret-cookie-signed-url-canary";
    public static IEnumerable<object[]> Methods => Enumerable.Range(0, 14).Select(i => new object[] { i });

    [Theory]
    [MemberData(nameof(Methods))]
    public async Task AllMethodsAcceptThePinnedJsonMediaTypeWithParametersAsync(int index)
    {
        using var handler = new Handler((_, _) => Task.FromResult(Response(200, Envelope(index), "Application/JSON")));
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://fixture.invalid") };
        await MistakeHttpContractConsumerTests.Call(new MistakeHttpClient(http, new CaptureLogger()), index);
        handler.Calls.Should().Be(1);
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public async Task AllMethodsClassifyStatusMediaPayloadAndTransportWithoutLeakingAsync(int index)
    {
        var cases = new (int Status, string Body, string Media, int Expected)[]
        {
            (400, "{\"success\":false,\"message\":\"" + Canary + "\"}", "application/json", 400),
            (409, "{\"success\":false,\"errorKind\":\"" + Canary + "\"}", "application/json", 409),
            (400, "{\"title\":\"" + Canary + "\"}", "application/json", 502),
            (409, "{\"success\":false,\"errorKind\":13}", "application/json", 502),
            (400, "{\"success\":false,\"message\":\"" + Canary + "\"}", "application/problem+json", 502),
            (200, "", "application/json", 502),
            (200, "{", "application/json", 502),
            (200, "{}", "application/json", 502),
            (200, "{\"success\":true,\"data\":null}", "application/json", 502),
            (200, Envelope(index), "text/plain", 502),
            (201, Envelope(index), "application/json", 502),
            (202, Envelope(index), "application/json", 502),
            (200, "{\"success\":false,\"data\":{}}", "application/json", 502)
        };
        foreach (var scenario in cases.Concat(new[] { 401, 403, 429, 500, 503, 302, 404 }
            .Where(status => index != 1 || status != 404).Select(status => (Status: status, Body: Canary, Media: "application/json", Expected: 502))))
        {
            using var handler = new Handler((request, ct) => Task.FromResult(Response(scenario.Status, scenario.Body, scenario.Media)));
            var logs = new CaptureLogger();
            using var http = new HttpClient(handler) { BaseAddress = new Uri("https://fixture.invalid/?" + Canary) };
            var action = () => MistakeHttpContractConsumerTests.Call(new MistakeHttpClient(http, logs), index);
            var thrown = (await action.Should().ThrowAsync<MistakeFailureException>()).Which;
            thrown.StatusCode.Should().Be(scenario.Expected);
            thrown.InnerException.Should().BeNull();
            (thrown.ToString() + thrown.PublicMessage + string.Join("", logs.Entries)).Should().NotContain(Canary);
            handler.Calls.Should().Be(1);
            logs.Exceptions.Should().BeEmpty();
        }
        using var transport = new Handler((_, _) => throw new HttpRequestException("https://provider.fixture.invalid/unknown?signature=" + Canary, new Exception("Bearer " + Canary + "; Cookie=" + Canary)));
        using var failed = new HttpClient(transport) { BaseAddress = new Uri("https://fixture.invalid") };
        var transportAction = () => MistakeHttpContractConsumerTests.Call(new MistakeHttpClient(failed, new CaptureLogger()), index);
        var unknown = (await transportAction.Should().ThrowAsync<MistakeFailureException>()).Which;
        unknown.Kind.Should().Be("transport_unknown");
        unknown.ToString().Should().NotContain(Canary);
        unknown.InnerException.Should().BeNull();
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public async Task AllMethodsCancelBeforeSendDuringSendAndDuringReadAsync(int index)
    {
        foreach (var phase in new[] { "before", "send", "read" })
        {
            using var caller = new CancellationTokenSource();
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var handler = new Handler(async (_, ct) =>
            {
                if (phase == "send") { entered.SetResult(); await Task.Delay(Timeout.InfiniteTimeSpan, ct); }
                return phase == "read" ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new BlockedContent(entered) }
                    : Response(200, Envelope(index));
            });
            using var http = new HttpClient(handler) { BaseAddress = new Uri("https://fixture.invalid") };
            if (phase == "before") caller.Cancel();
            var task = MistakeHttpContractConsumerTests.Call(new MistakeHttpClient(http, new CaptureLogger()), index, caller.Token);
            if (phase != "before") { await entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); caller.Cancel(); }
            var cancel = (await ((Func<Task>)(() => task)).Should().ThrowAsync<OperationCanceledException>()).Which;
            cancel.CancellationToken.Should().Be(caller.Token);
            cancel.InnerException.Should().BeNull();
            cancel.ToString().Should().NotContain(Canary);
            handler.Calls.Should().Be(phase == "before" ? 0 : 1);
        }
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public async Task AllMethodsDistinguishTimeoutAndDoNotRetryAsync(int index)
    {
        using var handler = new Handler((_, _) => throw new OperationCanceledException(Canary, new Exception(Canary)));
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://fixture.invalid") };
        var action = () => MistakeHttpContractConsumerTests.Call(new MistakeHttpClient(http, new CaptureLogger()), index);
        var failure = (await action.Should().ThrowAsync<MistakeFailureException>()).Which;
        failure.Kind.Should().Be("timeout"); failure.StatusCode.Should().Be(502);
        failure.ToString().Should().NotContain(Canary); handler.Calls.Should().Be(1);
    }

    [Fact]
    public async Task BodyReadHasTheSameBoundedTimeoutAsSendAsync()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new BlockedContent(entered) }));
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://fixture.invalid"), Timeout = TimeSpan.FromMilliseconds(100) };
        var action = () => MistakeHttpContractConsumerTests.Call(new MistakeHttpClient(http, new CaptureLogger()), 0);
        (await action.Should().ThrowAsync<MistakeFailureException>()).Which.Kind.Should().Be("timeout");
    }

    [Fact]
    public async Task Detail404DoesNotReadRemoteBodyAndValidEmptyPresignIsPreservedAsync()
    {
        using var handler = new Handler((_, _) => Task.FromResult(Response(404, Canary)));
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://fixture.invalid") };
        (await new MistakeHttpClient(http, new CaptureLogger()).GetMistakeItemAsync("item")).Should().BeNull();
        using var emptyHandler = new Handler((_, _) => Task.FromResult(Response(200, "{\"success\":true,\"data\":{\"url\":\"\",\"expirySeconds\":3600}}")));
        using var empty = new HttpClient(emptyHandler) { BaseAddress = new Uri("https://fixture.invalid") };
        (await new MistakeHttpClient(empty, new CaptureLogger()).GetPresignedUrlAsync("mistakes/image", 3600, null)).Url.Should().BeEmpty();
    }

    [Fact]
    public async Task BusinessFalseAndManagedPendingHaveFixedSafeMessagesAsync()
    {
        foreach (var index in new[] { 4, 6, 7, 8, 9, 11, 12 })
        {
            var data = MistakeHttpContractConsumerTests.Fixture(index);
            data["success"] = false;
            if (index != 6) data["errorMessage"] = Canary;
            using var handler = new Handler((_, _) => Task.FromResult(Response(200, new JsonObject { ["success"] = true, ["data"] = data.DeepClone() }.ToJsonString())));
            using var http = new HttpClient(handler) { BaseAddress = new Uri("https://fixture.invalid") };
            var client = new MistakeHttpClient(http, new CaptureLogger());
            object result = index switch
            {
                4 => await client.ReviewMistakeItemAsync("item", MistakeReviewStatus.Rejected, "actor", null, 0, 0, "reason"),
                6 => await client.DeleteMistakeItemAsync("item"),
                7 => await client.ReanalyzeMistakeItemAsync("item", "actor", "student", null),
                8 => await client.GetReanalyzeJobsAsync("actor", ["job"]),
                9 => await client.GetActiveReanalyzeJobsAsync("actor"),
                11 => await client.SubmitMistakeUploadAsync("student", 1, 7, ["mistakes/image"], null, "source"),
                _ => await client.CompleteUploadReviewAsync("source", "actor")
            };
            var safe = System.Text.Json.JsonSerializer.Serialize(result);
            safe.Should().Contain("\"Success\":false").And.NotContain(Canary);
        }
        foreach (var variant in new[] { "missing", "completed", "kind", "receipt" })
        {
            var data = MistakeHttpContractConsumerTests.Fixture(4);
            data["success"] = false; data["errorMessage"] = Canary;
            data["operationId"] = variant == "missing" ? null : "operation";
            data["returnState"] = variant == "completed" ? "Completed" : "Sending";
            data["errorKind"] = variant == "kind" ? Canary : "return_pending";
            if (variant == "receipt") data["confirmedRecordId"] = "10000000-0000-0000-0000-000000000001";
            using var handler = new Handler((_, _) => Task.FromResult(Response(202, new JsonObject { ["success"] = true, ["data"] = data.DeepClone() }.ToJsonString())));
            using var http = new HttpClient(handler) { BaseAddress = new Uri("https://fixture.invalid") };
            Func<Task> action = () => MistakeHttpContractConsumerTests.Call(new MistakeHttpClient(http, new CaptureLogger()), 4);
            await action.Should().ThrowAsync<MistakeFailureException>();
        }
    }

    [Fact]
    public async Task ConcurrentSuccessFailureAndCancellationDoNotShareStateAsync()
    {
        using var handler = new Handler((request, ct) =>
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(request.RequestUri!.Query.Contains("bad") ? Response(401, Canary) : Response(200, Envelope(0)));
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://fixture.invalid") };
        var client = new MistakeHttpClient(http, new CaptureLogger());
        await Task.WhenAll(Enumerable.Range(0, 30).Select(async i =>
        {
            var call = () => client.GetMistakeItemListAsync(i % 3 == 1 ? "bad" : "good", 0, 0, 0, 1, 20, i % 3 == 2 ? new CancellationToken(true) : default);
            if (i % 3 == 1) await call.Should().ThrowAsync<MistakeFailureException>();
            else if (i % 3 == 2) await call.Should().ThrowAsync<OperationCanceledException>();
            else (await call()).Items.Should().BeEmpty();
        }));
        handler.Calls.Should().Be(20);
    }

    [Theory]
    [InlineData(4)] [InlineData(5)] [InlineData(6)] [InlineData(7)]
    [InlineData(8)] [InlineData(10)] [InlineData(11)] [InlineData(12)] [InlineData(13)]
    public async Task ActualWireWriteAcceptedThenDisconnectedIsSentOnceAsync(int index)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
        try
        {
            var address = (IPEndPoint)listener.LocalEndpoint;
            var accepted = 0;
            var server = Task.Run(async () =>
            {
                using var socket = await listener.AcceptTcpClientAsync(); Interlocked.Increment(ref accepted);
                using var stream = socket.GetStream();
                var buffer = new byte[16384]; var received = "";
                while (!received.Contains("\r\n\r\n"))
                {
                    var count = await stream.ReadAsync(buffer); if (count == 0) break;
                    received += Encoding.ASCII.GetString(buffer, 0, count);
                }
                received.Should().StartWith(index == 6 ? "DELETE " : index == 10 ? "PUT " : "POST ");
                // Consume the complete request body before losing the response.
                var split = received.IndexOf("\r\n\r\n", StringComparison.Ordinal) + 4;
                var lengthHeader = received[..split].Split("\r\n").FirstOrDefault(h => h.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase));
                if (lengthHeader != null)
                {
                    var remaining = int.Parse(lengthHeader.Split(':')[1]) - Encoding.ASCII.GetByteCount(received[split..]);
                    while (remaining > 0)
                    {
                        var read = await stream.ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, remaining)));
                        read.Should().BeGreaterThan(0); remaining -= read;
                    }
                }
                else if (index == 6)
                {
                    // A bodyless DELETE need not carry Content-Length or chunk framing.
                    received[split..].Should().BeEmpty();
                }
                else
                {
                    received[..split].Should().Contain("Transfer-Encoding: chunked");
                    while (!received.EndsWith("\r\n0\r\n\r\n", StringComparison.Ordinal))
                    {
                        var read = await stream.ReadAsync(buffer); read.Should().BeGreaterThan(0);
                        received += Encoding.ASCII.GetString(buffer, 0, read);
                    }
                    received[split..].Should().Contain("{");
                }
            });
            using var http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }) { BaseAddress = new Uri($"http://127.0.0.1:{address.Port}"), Timeout = TimeSpan.FromSeconds(3) };
            var action = () => MistakeHttpContractConsumerTests.Call(new MistakeHttpClient(http, new CaptureLogger()), index);
            (await action.Should().ThrowAsync<MistakeFailureException>()).Which.StatusCode.Should().Be(502);
            await server.WaitAsync(TimeSpan.FromSeconds(5));
            accepted.Should().Be(1); listener.Pending().Should().BeFalse();
        }
        finally { listener.Stop(); }
    }

    [Fact]
    public async Task DiClientDoesNotLogRemoteQueryOrCredentialCanariesAsync()
    {
        var logs = new CaptureLogger();
        var services = new ServiceCollection(); services.AddLogging(b => b.AddProvider(logs));
        services.AddMistakeHttpClient("https://fixture.invalid");
        services.AddHttpClient<IMistakeHttpClient, MistakeHttpClient>().ConfigurePrimaryHttpMessageHandler(() => new Handler((_, _) => throw new HttpRequestException(Canary)));
        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IMistakeHttpClient>();
        Func<Task> action = () => client.GetActiveReanalyzeJobsAsync(Canary);
        await action.Should().ThrowAsync<MistakeFailureException>();
        string.Join("", logs.Entries).Should().NotContain(Canary); logs.Exceptions.Should().BeEmpty();
    }

    private static string Envelope(int index) => new JsonObject { ["success"] = true, ["data"] = MistakeHttpContractConsumerTests.Fixture(index) }.ToJsonString();
    private static HttpResponseMessage Response(int status, string body, string media = "application/json") => new((HttpStatusCode)status) { Content = new StringContent(body, Encoding.UTF8, media) };
    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        private int calls; public int Calls => calls;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref calls); var response = await send(request, ct); response.RequestMessage = request; return response;
        }
    }
    private sealed class BlockedContent : HttpContent
    {
        private readonly TaskCompletionSource entered;
        public BlockedContent(TaskCompletionSource entered)
        {
            this.entered = entered;
            Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
        }
        protected override bool TryComputeLength(out long length) { length = 0; return false; }
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => SerializeToStreamAsync(stream, context, default);
        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken ct)
        {
            entered.TrySetResult(); await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        }
    }
    private sealed class CaptureLogger : ILogger<MistakeHttpClient>, ILoggerProvider
    {
        public readonly System.Collections.Concurrent.ConcurrentBag<string> Entries = new();
        public readonly System.Collections.Concurrent.ConcurrentBag<Exception> Exceptions = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        { Entries.Add(formatter(state, exception)); if (exception != null) Exceptions.Add(exception); }
        public ILogger CreateLogger(string categoryName) => this;
        public void Dispose() { }
    }
}
