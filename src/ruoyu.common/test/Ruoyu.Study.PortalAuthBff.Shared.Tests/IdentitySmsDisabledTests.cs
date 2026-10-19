using System.Net;
using System.Text;
using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

public sealed class IdentitySmsDisabledTests
{
    private const string Disabled = "{\"success\":false,\"message\":\"private-body-canary\",\"code\":\"SMS_LOGIN_DISABLED\",\"accessToken\":\"token-canary\",\"userInfo\":{\"userId\":\"private-user\"}}";
    private static readonly IdentitySmsSettings Settings = new() { Authority = "http://identity.invalid", AppId = "app-canary", AppSecret = "secret-canary" };

    public static IEnumerable<object[]> Envelopes()
    {
        foreach (var status in new[] { 200, 201, 202, 204, 302, 400, 401, 403, 500 })
            foreach (var success in new[] { false, true })
                foreach (var code in new[] { "\"SMS_LOGIN_DISABLED\"", "\"sms_login_disabled\"", "\"unknown\"", "null", "3", "false", "{}", "[]" })
                    yield return [status, $"{{\"success\":{success.ToString().ToLowerInvariant()},\"message\":\"legacy\",\"code\":{code}}}", status == 200 && !success && code == "\"SMS_LOGIN_DISABLED\"", success];
        foreach (var body in new[] {
            "{\"message\":\"legacy\",\"code\":\"SMS_LOGIN_DISABLED\"}",
            "{\"success\":false,\"code\":\"SMS_LOGIN_DISABLED\"}",
            "{\"success\":false,\"message\":null,\"code\":\"SMS_LOGIN_DISABLED\"}",
            "{\"success\":false,\"message\":\"legacy\"}",
            "{\"success\":false,\"success\":false,\"message\":\"legacy\",\"code\":\"SMS_LOGIN_DISABLED\"}",
            "{\"success\":false,\"message\":\"legacy\",\"message\":\"legacy\",\"code\":\"SMS_LOGIN_DISABLED\"}",
            "{\"success\":false,\"message\":\"legacy\",\"code\":\"SMS_LOGIN_DISABLED\",\"code\":\"SMS_LOGIN_DISABLED\"}",
            "{\"Success\":false,\"message\":\"legacy\",\"code\":\"SMS_LOGIN_DISABLED\"}",
            "{\"success\":false,\"message\":\"legacy\",\"Code\":\"SMS_LOGIN_DISABLED\"}",
            "{\"success\":false,\"Success\":false,\"message\":\"legacy\",\"code\":\"SMS_LOGIN_DISABLED\"}" })
            yield return [200, body, false, false];
    }

    [Theory]
    [MemberData(nameof(Envelopes))]
    public async Task StatusSuccessAndOptionalCodePreserveLegacyOutcomesAsync(int status, string body, bool disabled, bool success)
    {
        foreach (var grant in new[] { "send", "sms", "password", "refresh" })
        {
            var handler = new Handler((_, _) => Task.FromResult(new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(body) }));
            var logs = new List<string>();
            try
            {
                var result = await CallAsync(grant, handler, logs);
                result.Reason.Should().Be(disabled && grant is "send" or "sms" ? IdentitySmsFailureReason.Disabled : null);
                result.Success.Should().Be(status is >= 200 and < 300 && success);
            }
            catch (HttpRequestException)
            {
                grant.Should().NotBe("send");
                status.Should().NotBeInRange(200, 299);
            }
            handler.Calls.Should().Be(1);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeclaredLegacyUtf16EncodingIsPreservedAsync(bool success)
    {
        foreach (var grant in new[] { "send", "sms", "password", "refresh" })
        {
            var body = success ? "{\"success\":true,\"message\":\"合法响应\",\"code\":42}" : Disabled;
            var handler = new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent(body, Encoding.Unicode, "application/json") }));
            var result = await CallAsync(grant, handler, []);
            result.Success.Should().Be(success);
            result.Reason.Should().Be(!success && grant is "send" or "sms" ? IdentitySmsFailureReason.Disabled : null);
            handler.Calls.Should().Be(1);
        }
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("")]
    [InlineData("{broken")]
    [InlineData("{\"success\":\"private-body-canary\"}")]
    [InlineData("{\"success\":false,\"message\":42,\"code\":\"SMS_LOGIN_DISABLED\"}")]
    public async Task RequiredMalformedFieldsUseSanitizedFailureAsync(string body)
    {
        foreach (var grant in new[] { "send", "sms", "password", "refresh" })
        {
            var logs = new List<string>();
            var handler = new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) }));
            if (grant == "send") (await CallAsync(grant, handler, logs)).Should().Be((false, (IdentitySmsFailureReason?)null));
            else
            {
                var error = await Assert.ThrowsAsync<HttpRequestException>(() => CallAsync(grant, handler, logs));
                error.InnerException.Should().BeNull(); AssertPrivateAbsent(error.ToString());
            }
            AssertPrivateAbsent(string.Join(" ", logs)); handler.Calls.Should().Be(1);
        }
    }

    [Theory]
    [InlineData("send")]
    [InlineData("sms")]
    [InlineData("password")]
    [InlineData("refresh")]
    public async Task CancellationWinsBeforeSendDuringSendReadAfterResultAndFailureAsync(string grant)
    {
        foreach (var phase in new[] { "before", "send", "read", "result", "transport-race", "read-race" })
        {
            using var cancellation = new CancellationTokenSource();
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var logs = new List<string>();
            if (phase == "before") cancellation.Cancel();
            var handler = new Handler(async (_, ct) =>
            {
                if (phase == "send") { started.SetResult(); await Task.Delay(Timeout.Infinite, ct); }
                if (phase == "transport-race") { cancellation.Cancel(); throw new HttpRequestException("exception-canary"); }
                if (phase == "result") cancellation.Cancel();
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = phase is "read" or "read-race"
                        ? new StreamContent(new ReadStream(async token =>
                        {
                            if (phase == "read-race") { cancellation.Cancel(); throw new IOException("exception-canary"); }
                            started.SetResult(); await Task.Delay(Timeout.Infinite, token); return 0;
                        })) : new StringContent(Disabled)
                };
            });
            var pending = CallAsync(grant, handler, logs, cancellation.Token);
            if (phase is "send" or "read") { await started.Task.WaitAsync(TimeSpan.FromSeconds(5)); cancellation.Cancel(); }
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
            handler.Calls.Should().Be(phase == "before" ? 0 : 1); logs.Should().BeEmpty();
        }
    }

    [Theory]
    [InlineData("send", "io")]
    [InlineData("sms", "io")]
    [InlineData("send", "timeout")]
    [InlineData("sms", "timeout")]
    [InlineData("send", "transport")]
    [InlineData("sms", "transport")]
    public async Task OperationalFailuresAreSafeAndNeverRetriedAsync(string grant, string failure)
    {
        var logs = new List<string>();
        var handler = new Handler((_, _) => failure == "transport"
            ? Task.FromException<HttpResponseMessage>(new HttpRequestException("exception-canary secret-canary"))
            : Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new ReadStream(ct =>
                failure == "io" ? ValueTask.FromException<int>(new IOException("exception-canary")) : WaitForDeadlineAsync(ct))) }));
        if (grant == "send") (await CallAsync(grant, handler, logs)).Should().Be((false, (IdentitySmsFailureReason?)null));
        else
        {
            var error = await Assert.ThrowsAsync<HttpRequestException>(() => CallAsync(grant, handler, logs));
            error.InnerException.Should().BeNull(); AssertPrivateAbsent(error.ToString());
        }
        handler.Calls.Should().Be(1); logs.Should().NotBeEmpty(); AssertPrivateAbsent(string.Join(" ", logs));
    }

    [Theory]
    [InlineData("send", 302)]
    [InlineData("sms", 302)]
    [InlineData("password", 302)]
    [InlineData("refresh", 302)]
    [InlineData("send", 307)]
    [InlineData("sms", 307)]
    [InlineData("send", 308)]
    [InlineData("sms", 308)]
    public async Task ProductionActionTransportNeverFollowsRedirectOrReplaysCookiesAndTracingAsync(string grant, int status)
    {
        var builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0));
        await using var server = builder.Build();
        var actions = 0; var redirects = 0;
        Task ReplyAsync(HttpContext context)
        {
            actions++;
            context.Request.Headers["X-Admin-AppId"].ToString().Should().Be("loopback-app");
            context.Request.Headers["X-Admin-AppSecret"].ToString().Should().Be("loopback-secret");
            foreach (var name in new[] { "Cookie", "Authorization", "traceparent", "tracestate", "baggage", "Request-Id", "Correlation-Context", "Accept-Encoding" })
                context.Request.Headers.ContainsKey(name).Should().BeFalse();
            context.Response.Headers.SetCookie = "private=cookie-canary; Path=/";
            context.Response.StatusCode = status; context.Response.Headers.Location = "/redirect-target";
            return Task.CompletedTask;
        }
        server.MapPost("/api/auth/sms-code", ReplyAsync); server.MapPost("/api/auth/token", ReplyAsync);
        server.Map("/redirect-target", () => { redirects++; return Results.Text(Disabled, "application/json"); });
        await server.StartAsync();
        var authority = server.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        var services = new ServiceCollection(); services.AddLogging(); services.AddIdentitySmsActions();
        services.Configure<IdentitySmsSettings>(o => { o.Authority = authority; o.AppId = "loopback-app"; o.AppSecret = "loopback-secret"; });
        await using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IHttpClientFactory>();
        using var activity = new Activity("caller").SetIdFormat(ActivityIdFormat.W3C).AddBaggage("private", "trace-canary").Start();
        for (var i = 0; i < 2; i++)
        {
            if (grant == "send")
            {
                var result = await new IdentitySmsService(factory, provider.GetRequiredService<IOptions<IdentitySmsSettings>>(), provider.GetRequiredService<ILogger<IdentitySmsService>>()).SendAsync("phone-canary", "user");
                result.Success.Should().BeFalse(); result.Reason.Should().BeNull();
            }
            else
            {
                var exchange = new IdentityTokenExchange(factory, provider.GetRequiredService<IOptions<IdentitySmsSettings>>(), provider.GetRequiredService<ILogger<IdentityTokenExchange>>());
                var request = grant == "sms" ? IdentityTokenRequest.ForSms("phone-canary", "otp-canary", "user") : grant == "password"
                    ? IdentityTokenRequest.ForPassword("account-canary", "password-canary", "user") : IdentityTokenRequest.ForRefreshToken("token-canary", "user");
                var error = await Assert.ThrowsAsync<HttpRequestException>(() => exchange.ExchangeAsync(request));
                AssertPrivateAbsent(error.ToString());
            }
        }
        actions.Should().Be(2); redirects.Should().Be(0);
        await server.StopAsync();
    }

    private static async ValueTask<int> WaitForDeadlineAsync(CancellationToken ct)
    {
        ct.IsCancellationRequested.Should().BeFalse();
        await Task.Delay(TimeSpan.FromSeconds(9), ct);
        ct.IsCancellationRequested.Should().BeFalse();
        try { await Task.Delay(Timeout.Infinite, ct); }
        finally { ct.IsCancellationRequested.Should().BeTrue(); }
        return 0;
    }

    private static async Task<(bool Success, IdentitySmsFailureReason? Reason)> CallAsync(string grant, Handler handler, List<string> logs, CancellationToken ct = default)
    {
        var factory = new Factory(handler);
        if (grant == "send")
        {
            var result = await new IdentitySmsService(factory, Options.Create(Settings), new Logger<IdentitySmsService>(logs)).SendAsync("phone-canary", "user", ct);
            return (result.Success, result.Reason);
        }
        var request = grant switch
        {
            "sms" => IdentityTokenRequest.ForSms("phone-canary", "otp-canary", "user"),
            "password" => IdentityTokenRequest.ForPassword("account-canary", "password-canary", "user"),
            _ => IdentityTokenRequest.ForRefreshToken("token-canary", "user")
        };
        var token = await new IdentityTokenExchange(factory, Options.Create(Settings), new Logger<IdentityTokenExchange>(logs)).ExchangeAsync(request, ct);
        return (token.Success, token.Reason);
    }
    private static void AssertPrivateAbsent(string text)
    { foreach (var marker in new[] { "phone-canary", "otp-canary", "secret-canary", "token-canary", "password-canary", "private-body-canary", "exception-canary" }) text.Should().NotContain(marker); }
    private sealed class Factory(Handler handler) : IHttpClientFactory
    { public HttpClient CreateClient(string name) => new(handler, false); }
    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++; request.Headers.Select(x => x.Key).Should().BeEquivalentTo("X-Admin-AppId", "X-Admin-AppSecret");
            request.Headers.GetValues("X-Admin-AppId").Should().Equal(Settings.AppId);
            request.Headers.GetValues("X-Admin-AppSecret").Should().Equal(Settings.AppSecret);
            return send(request, ct);
        }
    }
    private sealed class Logger<T>(List<string> logs) : ILogger<T>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        { logs.Add(formatter(state, exception)); if (exception != null) logs.Add(exception.ToString()); }
    }
    private sealed class ReadStream(Func<CancellationToken, ValueTask<int>> read) : Stream
    {
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException(); public override long Position { get => 0; set => throw new NotSupportedException(); }
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default) => read(ct);
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException(); public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException(); public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
