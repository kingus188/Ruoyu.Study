using System.Diagnostics;
using System.Net;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Options;
using Moq;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

public sealed class IdentityLoginOptionsClientTests
{
    private const string Valid = "{\"passwordEnabled\":true,\"smsLoginEnabled\":false}";
    private const string Secret = "private-provider-canary";
    private readonly Mock<ILogger<IdentityLoginOptionsClient>> _logger = new();

    private IdentityLoginOptionsClient Create(Handler handler, IdentitySmsSettings? settings = null, TimeProvider? clock = null)
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(x => x.CreateClient(IdentityLoginOptionsClient.HttpClientName))
            .Returns(() => new HttpClient(handler, false) { Timeout = Timeout.InfiniteTimeSpan });
        return new(factory.Object, Options.Create(settings ?? new()
        {
            Authority = "https://identity.invalid/", AppId = "app-canary", AppSecret = "secret-canary"
        }), _logger.Object, clock);
    }

    [Fact]
    public async Task SendsOnlyFixedConfiguredApplicationRequestAsync()
    {
        using var handler = new Handler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Get);
            request.RequestUri!.AbsoluteUri.Should().Be("https://identity.invalid/api/gateway/auth-capabilities");
            request.Content.Should().BeNull();
            request.Headers.Select(x => x.Key).Should().BeEquivalentTo("X-Admin-AppId", "X-Admin-AppSecret", "X-Browser-Session");
            request.Headers.GetValues("X-Admin-AppId").Single().Should().Be("app-canary");
            request.Headers.GetValues("X-Admin-AppSecret").Single().Should().Be("secret-canary");
            return Task.FromResult(Reply(200, Valid));
        });
        (await Create(handler).GetAsync()).Should().Be(new IdentityLoginOptions(true, false));
        handler.Calls.Should().Be(1);
        _logger.Invocations.Should().BeEmpty();
    }

    [Theory]
    [InlineData(200, "")]
    [InlineData(200, " ")]
    [InlineData(200, "null")]
    [InlineData(200, "[]")]
    [InlineData(200, "true")]
    [InlineData(200, "{}")]
    [InlineData(200, "<html>private-provider-canary</html>")]
    [InlineData(200, "{\"passwordEnabled\":true}")]
    [InlineData(200, "{\"passwordEnabled\":true,\"smsLoginEnabled\":\"false\"}")]
    [InlineData(200, "{\"passwordEnabled\":0,\"smsLoginEnabled\":false}")]
    [InlineData(200, "{\"passwordEnabled\":null,\"smsLoginEnabled\":false}")]
    [InlineData(200, "{\"passwordEnabled\":true,\"SmsLoginEnabled\":false}")]
    [InlineData(200, "{\"passwordEnabled\":true,\"smsLoginEnabled\":false,\"extra\":true}")]
    [InlineData(200, "{\"passwordEnabled\":true,\"smsLoginEnabled\":false,\"smsLoginEnabled\":true}")]
    [InlineData(200, "{\"passwordEnabled\":false,\"passwordEnabled\":true,\"smsLoginEnabled\":false}")]
    [InlineData(200, "{\"passwordEnabled\":true,\"smsLoginEnabled\":false}{}")]
    [InlineData(201, "{\"passwordEnabled\":true,\"smsLoginEnabled\":true}")]
    [InlineData(204, "")]
    [InlineData(301, "private-provider-canary")]
    [InlineData(307, "private-provider-canary")]
    [InlineData(308, "private-provider-canary")]
    [InlineData(400, "private-provider-canary")]
    [InlineData(401, "private-provider-canary")]
    [InlineData(403, "private-provider-canary")]
    [InlineData(404, "private-provider-canary")]
    [InlineData(429, "private-provider-canary")]
    [InlineData(500, "private-provider-canary")]
    public async Task InvalidContractAlwaysFailsSafelyWithoutRetryAsync(int status, string body)
    {
        using var handler = new Handler((_, _) => Task.FromResult(Reply(status, body)));
        (await Create(handler).GetAsync()).Should().BeNull();
        handler.Calls.Should().Be(1);
        AssertSafeLogs();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ProjectsEachBooleanWithoutInventingDefaultsAsync(bool password, bool sms)
    {
        using var handler = new Handler((_, _) => Task.FromResult(Reply(200,
            $"{{\"smsLoginEnabled\":{sms.ToString().ToLowerInvariant()},\"passwordEnabled\":{password.ToString().ToLowerInvariant()}}}")));
        (await Create(handler).GetAsync()).Should().Be(new IdentityLoginOptions(password, sms));
    }

    [Theory]
    [InlineData(4096, null, true)]
    [InlineData(4097, null, false)]
    [InlineData(4097, 1L, false)]
    [InlineData(4096, 4096L, true)]
    [InlineData(4097, 4097L, false)]
    public async Task CompleteStreamMustFitCapRegardlessOfDeclaredLengthAsync(int size, long? declared, bool accepted)
    {
        var stream = new ProbeStream(Encoding.UTF8.GetBytes(Valid.PadRight(size)));
        using var handler = new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ProbeContent(stream, declared)
        }));
        (await Create(handler).GetAsync() is not null).Should().Be(accepted);
        stream.Disposed.Should().BeTrue();
        stream.BytesRead.Should().Be(declared > 4096 ? 0 : size);
        handler.Calls.Should().Be(1);
    }

    [Theory]
    [InlineData(401)]
    [InlineData(404)]
    [InlineData(307)]
    public async Task Non200NeverReadsIrrelevantProviderBodyAsync(int status)
    {
        var reads = 0;
        using var handler = new Handler((_, _) => Task.FromResult(new HttpResponseMessage((HttpStatusCode)status)
        { Content = new ProbeContent(new ProbeStream([], _ => { reads++; throw new IOException(Secret); })) }));
        (await Create(handler).GetAsync()).Should().BeNull();
        reads.Should().Be(0); handler.Calls.Should().Be(1); AssertSafeLogs();
    }

    [Theory]
    [InlineData("send")]
    [InlineData("read")]
    [InlineData("open-stream")]
    [InlineData("timeout")]
    public async Task TransportFailuresAreSafeAsync(string phase)
    {
        using var handler = new Handler((_, _) => phase == "send"
            ? Task.FromException<HttpResponseMessage>(new HttpRequestException(Secret))
            : phase == "timeout" ? Task.FromException<HttpResponseMessage>(new OperationCanceledException(Secret))
            : Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = phase == "open-stream" ? new BrokenContent() : new ProbeContent(new ProbeStream([], _ => throw new IOException(Secret)))
            }));
        (await Create(handler).GetAsync()).Should().BeNull();
        handler.Calls.Should().Be(1);
        AssertSafeLogs();
    }

    [Theory]
    [InlineData("before")]
    [InlineData("send")]
    [InlineData("read")]
    [InlineData("eof")]
    [InlineData("protocol")]
    [InlineData("transport")]
    [InlineData("deadline")]
    public async Task CallerCancellationWinsEveryOutcomeAsync(string phase)
    {
        using var caller = new CancellationTokenSource();
        var clock = new ManualClock();
        using var handler = new Handler((_, _) =>
        {
            if (phase is "send" or "protocol" or "transport" or "deadline") caller.Cancel();
            if (phase == "transport") throw new HttpRequestException(Secret);
            if (phase == "deadline") clock.Advance(TimeSpan.FromSeconds(10));
            var stream = new ProbeStream(Encoding.UTF8.GetBytes(phase == "protocol" ? "bad" : Valid), _ =>
            {
                if (phase == "read") { caller.Cancel(); throw new IOException(Secret); }
            }, () => { if (phase == "eof") caller.Cancel(); });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ProbeContent(stream) });
        });
        if (phase == "before") caller.Cancel();
        var act = () => Create(handler, clock: clock).GetAsync(caller.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
        handler.Calls.Should().Be(phase == "before" ? 0 : 1);
        _logger.Invocations.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FixedTenSecondDeadlineIncludesCompleteReadAsync(bool reading)
    {
        var clock = new ManualClock();
        using var handler = new Handler(async (_, ct) =>
        {
            clock.Advance(TimeSpan.FromSeconds(9));
            ct.IsCancellationRequested.Should().BeFalse();
            if (reading) return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ProbeContent(new ProbeStream(Encoding.UTF8.GetBytes(Valid), token =>
                {
                    token.IsCancellationRequested.Should().BeFalse();
                    clock.Advance(TimeSpan.FromSeconds(1));
                    token.IsCancellationRequested.Should().BeTrue();
                    token.ThrowIfCancellationRequested();
                }))
            };
            clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(Timeout.Infinite, ct);
            return Reply(200, Valid);
        });
        (await Create(handler, clock: clock).GetAsync()).Should().BeNull();
        handler.Calls.Should().Be(1);
        AssertSafeLogs();
    }

    [Theory]
    [InlineData("", "app", "secret")]
    [InlineData("not an authority", "app", "secret")]
    [InlineData("file:///tmp/identity", "app", "secret")]
    [InlineData("https://user:password@identity.invalid", "app", "secret")]
    [InlineData("https://identity.invalid?app=x", "app", "secret")]
    [InlineData("https://identity.invalid", "", "secret")]
    [InlineData("https://identity.invalid", "app", " ")]
    [InlineData("https://identity.invalid", "app", "invalid\r\nheader")]
    public async Task InvalidConfigurationFailsSafelyBeforeSendAsync(string authority, string id, string secret)
    {
        using var handler = new Handler((_, _) => throw new Exception("Must not send"));
        (await Create(handler, new() { Authority = authority, AppId = id, AppSecret = secret }).GetAsync()).Should().BeNull();
        handler.Calls.Should().Be(0);
        AssertSafeLogs();
    }

    [Fact]
    public async Task IndependentApplicationsAndConcurrentCancellationKeepFreshPolicyAsync()
    {
        var policy = new Dictionary<string, bool> { ["USER"] = false, ["TEACHER"] = true };
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new Handler(async (request, ct) =>
        {
            var app = request.Headers.GetValues("X-Admin-AppId").Single();
            request.Headers.GetValues("X-Admin-AppSecret").Single().Should().Be(app + "-secret");
            if (request.Headers.GetValues("X-Admin-AppId").Single() == "USER") await gate.Task.WaitAsync(ct);
            return Reply(200, $"{{\"passwordEnabled\":true,\"smsLoginEnabled\":{policy[app].ToString().ToLowerInvariant()}}}");
        });
        var clients = policy.Keys.Select(app => Create(handler, new() { Authority = "https://identity.invalid", AppId = app, AppSecret = app + "-secret" })).ToArray();
        using var caller = new CancellationTokenSource();
        var cancelled = clients[0].GetAsync(caller.Token);
        var other = await Task.WhenAll(clients.Skip(1).Select(x => x.GetAsync()));
        caller.Cancel();
        await FluentActions.Awaiting(() => cancelled).Should().ThrowAsync<OperationCanceledException>();
        other.Should().OnlyContain(x => x == new IdentityLoginOptions(true, true));
        gate.SetResult();
        (await clients[0].GetAsync()).Should().Be(new IdentityLoginOptions(true, false));
        policy["USER"] = true;
        (await clients[0].GetAsync()).Should().Be(new IdentityLoginOptions(true, true));
        handler.Calls.Should().Be(clients.Length + 2);
    }

    [Theory]
    [InlineData(307)]
    [InlineData(308)]
    public async Task ProductionHandlerRejectsRedirectCookiesCompressionAndTracingAsync(int status)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0));
        await using var server = builder.Build();
        var source = 0; var replay = 0;
        server.MapGet("/api/gateway/auth-capabilities", (HttpContext context) =>
        {
            Interlocked.Increment(ref source);
            context.Request.Headers.Cookie.ToString().Should().BeEmpty();
            context.Request.Headers.Authorization.ToString().Should().BeEmpty();
            foreach (var header in new[] { "traceparent", "tracestate", "baggage", "Request-Id", "Correlation-Context", "Accept-Encoding" })
                context.Request.Headers.ContainsKey(header).Should().BeFalse();
            context.Request.Headers["X-Admin-AppId"].ToString().Should().Be("loopback-app");
            context.Request.Headers["X-Admin-AppSecret"].ToString().Should().Be("loopback-secret");
            context.Response.StatusCode = status;
            context.Response.Headers.Location = "/redirect-target";
            context.Response.Headers.SetCookie = "identity=cookie-canary; Path=/";
            return Task.CompletedTask;
        });
        server.MapGet("/redirect-target", () => { Interlocked.Increment(ref replay); return Results.Ok(); });
        await server.StartAsync();
        var address = server.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        var services = new ServiceCollection();
        services.AddLogging();
        services.Configure<IdentitySmsSettings>(o => { o.Authority = address; o.AppId = "loopback-app"; o.AppSecret = "loopback-secret"; });
        services.AddIdentityLoginOptions();
        await using var provider = services.BuildServiceProvider();
        using var activity = new Activity("incoming").SetIdFormat(ActivityIdFormat.W3C).AddBaggage("private", Secret).Start();
        var client = provider.GetRequiredService<IIdentityLoginOptionsClient>();
        for (var i = 0; i < 2; i++) (await client.GetAsync()).Should().BeNull();
        source.Should().Be(2); replay.Should().Be(0);
        await server.StopAsync();
    }

    private void AssertSafeLogs()
    {
        var text = string.Join(" ", _logger.Invocations.SelectMany(x => x.Arguments).Select(x => x?.ToString()));
        foreach (var secret in new[] { Secret, "secret-canary", "identity.invalid", "invalid", "header" }) text.Should().NotContain(secret);
        _logger.Invocations.Where(x => x.Method.Name == "Log").Should().OnlyContain(x => x.Arguments[3] == null);
    }

    private static HttpResponseMessage Reply(int status, string body) => new((HttpStatusCode)status) { Content = new StringContent(body) };

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        private int _calls;
        public int Calls => _calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        { Interlocked.Increment(ref _calls); return send(request, ct); }
    }

    private sealed class ProbeContent(ProbeStream stream, long? declared = null) : HttpContent
    {
        protected override Task<Stream> CreateContentReadStreamAsync() => Task.FromResult<Stream>(stream);
        protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken ct) => Task.FromResult<Stream>(stream);
        protected override Task SerializeToStreamAsync(Stream target, TransportContext? context) => throw new IOException(Secret);
        protected override bool TryComputeLength(out long length) { length = declared ?? 0; return declared.HasValue; }
        protected override void Dispose(bool disposing) { stream.Dispose(); base.Dispose(disposing); }
    }

    private sealed class ProbeStream(byte[] bytes, Action<CancellationToken>? before = null, Action? eof = null) : MemoryStream(bytes)
    {
        public int BytesRead { get; private set; }
        public bool Disposed { get; private set; }
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            before?.Invoke(ct); ct.ThrowIfCancellationRequested();
            var count = Math.Min(buffer.Length, Math.Min(17, (int)(Length - Position)));
            if (count == 0) { eof?.Invoke(); return ValueTask.FromResult(0); }
            var read = Read(buffer.Span[..count]); BytesRead += read; return ValueTask.FromResult(read);
        }
        protected override void Dispose(bool disposing) { Disposed = true; base.Dispose(disposing); }
    }

    private sealed class BrokenContent : HttpContent
    {
        protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken ct) => throw new IOException(Secret);
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => throw new IOException(Secret);
        protected override bool TryComputeLength(out long length) { length = 0; return false; }
    }

    private sealed class ManualClock : TimeProvider
    {
        private TimeSpan _elapsed;
        private readonly List<ManualTimer> _timers = [];
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        { var timer = new ManualTimer(callback, state, _elapsed + dueTime); _timers.Add(timer); return timer; }
        public void Advance(TimeSpan amount)
        { _elapsed += amount; foreach (var timer in _timers.ToArray()) if (!timer.Disposed && timer.Due <= _elapsed) timer.Fire(); }
        private sealed class ManualTimer(TimerCallback callback, object? state, TimeSpan due) : ITimer
        {
            public TimeSpan Due { get; } = due;
            public bool Disposed { get; private set; }
            public void Fire() { Disposed = true; callback(state); }
            public bool Change(TimeSpan dueTime, TimeSpan period) => throw new NotSupportedException();
            public void Dispose() => Disposed = true;
            public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
        }
    }
}
