using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Options;
using Moq;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

public sealed class IdentityPasswordChangeClientTests
{
    private const string Current = " current-password-canary ";
    private const string New = " new-password-canary ";
    private const string Token = "bearer-token-canary";
    private const string ResponseSecret = "response-secret-canary";
    private readonly Mock<ILogger<IdentityPasswordChangeClient>> _logger = new();
    private readonly PasswordChangeRequest _request = new() { CurrentPassword = Current, NewPassword = New };

    private IdentityPasswordChangeClient Create(Handler handler, TimeSpan? timeout = null)
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient(IdentityPasswordChangeClient.HttpClientName))
            .Returns(() => new HttpClient(handler, false) { Timeout = timeout ?? TimeSpan.FromSeconds(10) });
        return new(factory.Object, Options.Create(new IdentitySmsSettings
        {
            Authority = "https://identity.invalid/", AppId = "app-canary", AppSecret = "app-secret-canary"
        }), _logger.Object);
    }

    [Fact]
    public async Task SendsOnlyPasswordsAndSameBearerOnceAsync()
    {
        using var handler = new Handler(async (request, ct) =>
        {
            request.Method.Should().Be(HttpMethod.Post);
            request.RequestUri!.AbsoluteUri.Should().Be("https://identity.invalid/api/profile/password");
            request.Headers.Authorization.Should().Be(new AuthenticationHeaderValue("Bearer", Token));
            request.Headers.Contains("X-Admin-AppId").Should().BeFalse();
            request.Headers.Contains("X-Admin-AppSecret").Should().BeFalse();
            request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
            using var json = JsonDocument.Parse(await request.Content.ReadAsStringAsync(ct));
            json.RootElement.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("currentPassword", "newPassword");
            json.RootElement.GetProperty("currentPassword").GetString().Should().Be(Current);
            json.RootElement.GetProperty("newPassword").GetString().Should().Be(New);
            return Reply(200, "{\"success\":true,\"message\":\"response-secret-canary\"}");
        });
        (await Create(handler).ChangeAsync(_request, Token)).Should().Be(IdentityPasswordChangeResult.Changed);
        handler.Calls.Should().Be(1);
        AssertNoSecrets();
    }

    [Theory]
    [InlineData(200, "{\"success\":true}", IdentityPasswordChangeResult.Changed)]
    [InlineData(200, "", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(200, " ", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(200, "null", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(200, "[]", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(200, "true", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(200, "{}", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(200, "{\"success\":false}", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(200, "{\"success\":\"true\"}", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(200, "{\"success\":1}", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(200, "response-secret-canary is not JSON", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(400, "{\"message\":\"Wrong current password.\"}", IdentityPasswordChangeResult.CurrentPasswordIncorrect)]
    [InlineData(400, "{\"message\":\"Password must contain a number.\"}", IdentityPasswordChangeResult.NewPasswordWeak)]
    [InlineData(400, "{\"message\":\"wrong current password.\"}", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(400, "{\"message\":\"Password Must contain a number.\"}", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(400, "{\"message\":\"Wrong current password. \"}", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(400, "{\"message\":42}", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(400, "{}", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(400, "", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(400, "[]", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(400, "response-secret-canary", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(401, "response-secret-canary", IdentityPasswordChangeResult.SessionExpired)]
    [InlineData(403, "response-secret-canary", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(204, "", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(302, "{\"success\":true}", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(307, "{\"success\":true}", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(308, "{\"success\":true}", IdentityPasswordChangeResult.Unavailable)]
    [InlineData(500, "response-secret-canary", IdentityPasswordChangeResult.Unavailable)]
    public async Task ClassifiesExactContractWithoutRetryOrRawOutputAsync(
        int status, string body, IdentityPasswordChangeResult expected)
    {
        using var handler = new Handler((_, _) => Task.FromResult(Reply(status, body)));
        var result = await Create(handler).ChangeAsync(_request, Token);
        result.Should().Be(expected);
        handler.Calls.Should().Be(1);
        AssertNoSecrets(result.ToString());
    }

    [Theory]
    [InlineData(401, IdentityPasswordChangeResult.SessionExpired)]
    [InlineData(403, IdentityPasswordChangeResult.Unavailable)]
    [InlineData(307, IdentityPasswordChangeResult.Unavailable)]
    public async Task IrrelevantBodiesAreNeverReadAsync(int status, IdentityPasswordChangeResult expected)
    {
        var reads = 0;
        using var handler = new Handler((_, _) => Task.FromResult(new HttpResponseMessage((HttpStatusCode)status)
        {
            Content = new FailingContent(_ =>
            {
                reads++;
                return Task.FromException(new IOException(ResponseSecret));
            })
        }));
        (await Create(handler).ChangeAsync(_request, Token)).Should().Be(expected);
        reads.Should().Be(0);
        handler.Calls.Should().Be(1);
        AssertNoSecrets();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task SendAndReadFailureOrTimeoutBecomesUnavailableAsync(bool reading, bool timeout)
    {
        Exception failure = timeout ? new OperationCanceledException(ResponseSecret) : new IOException(ResponseSecret);
        using var handler = new Handler((_, _) => reading
            ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new FailingContent(_ => Task.FromException(failure)) })
            : Task.FromException<HttpResponseMessage>(timeout ? failure : new HttpRequestException(ResponseSecret)));
        (await Create(handler).ChangeAsync(_request, Token)).Should().Be(IdentityPasswordChangeResult.Unavailable);
        handler.Calls.Should().Be(1);
        AssertNoSecrets();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RealHttpClientTimeoutIncludesContentReadAsync(bool reading)
    {
        using var handler = new Handler(async (_, ct) =>
        {
            if (reading) return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new FailingContent(token => Task.Delay(Timeout.Infinite, token))
            };
            await Task.Delay(Timeout.Infinite, ct);
            return Reply(200, "{\"success\":true}");
        });
        (await Create(handler, TimeSpan.FromMilliseconds(30)).ChangeAsync(_request, Token))
            .Should().Be(IdentityPasswordChangeResult.Unavailable);
        handler.Calls.Should().Be(1);
        AssertNoSecrets();
    }

    [Theory]
    [InlineData("before")]
    [InlineData("send")]
    [InlineData("read")]
    [InlineData("response")]
    public async Task IncomingCancellationAlwaysPropagatesAsync(string phase)
    {
        using var cancellation = new CancellationTokenSource();
        using var handler = new Handler(async (_, ct) =>
        {
            if (phase == "send")
            {
                cancellation.Cancel();
                await Task.Delay(Timeout.Infinite, ct);
            }
            if (phase == "read") return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new FailingContent(token =>
                {
                    cancellation.Cancel();
                    return Task.Delay(Timeout.Infinite, token);
                })
            };
            if (phase == "response") cancellation.Cancel();
            return Reply(200, "{\"success\":true}");
        });
        if (phase == "before") cancellation.Cancel();
        var act = () => Create(handler).ChangeAsync(_request, Token, cancellation.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
        handler.Calls.Should().Be(phase == "before" ? 0 : 1);
        _logger.Invocations.Should().BeEmpty();
    }

    [Theory]
    [InlineData(307)]
    [InlineData(308)]
    public async Task ProductionRegistrationDoesNotFollowRedirectOrStoreCookiesAsync(int status)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        await using var server = builder.Build();
        var sourceCalls = 0;
        var replayCalls = 0;
        server.MapPost("/api/profile/password", (HttpContext context) =>
        {
            Interlocked.Increment(ref sourceCalls);
            context.Request.Headers.Cookie.ToString().Should().BeEmpty();
            context.Response.StatusCode = status;
            context.Response.Headers.Location = "/replayed";
            context.Response.Headers.SetCookie = "secret=cookie-canary; Path=/";
            return Task.CompletedTask;
        });
        server.MapPost("/replayed", () => { Interlocked.Increment(ref replayCalls); return Results.Ok(new { success = true }); });
        await server.StartAsync();
        var address = server.Services.GetRequiredService<IServer>().Features
            .Get<IServerAddressesFeature>()!.Addresses.Single();
        var services = new ServiceCollection();
        services.AddLogging();
        services.Configure<IdentitySmsSettings>(options => options.Authority = address);
        services.AddIdentityPasswordChange();
        await using var provider = services.BuildServiceProvider();
        using var http = provider.GetRequiredService<IHttpClientFactory>().CreateClient(IdentityPasswordChangeClient.HttpClientName);
        http.Timeout.Should().Be(TimeSpan.FromSeconds(10));
        var client = provider.GetRequiredService<IIdentityPasswordChangeClient>();
        for (var i = 0; i < 2; i++)
            (await client.ChangeAsync(_request, Token)).Should().Be(IdentityPasswordChangeResult.Unavailable);
        sourceCalls.Should().Be(2);
        replayCalls.Should().Be(0);
        await server.StopAsync();
    }

    [Fact]
    public async Task ConcurrentRequestsKeepTheirOwnCredentialsAsync()
    {
        var arrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var count = 0;
        using var handler = new Handler(async (request, ct) =>
        {
            if (Interlocked.Increment(ref count) == 2) arrived.SetResult();
            await arrived.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            json.RootElement.GetProperty("currentPassword").GetString()
                .Should().Be(request.Headers.Authorization!.Parameter);
            return Reply(200, "{\"success\":true}");
        });
        var client = Create(handler);
        var results = await Task.WhenAll(Enumerable.Range(1, 2).Select(i =>
            client.ChangeAsync(new PasswordChangeRequest { CurrentPassword = "token" + i, NewPassword = New }, "token" + i)));
        results.Should().OnlyContain(result => result == IdentityPasswordChangeResult.Changed);
        handler.Calls.Should().Be(2);
    }

    private void AssertNoSecrets(string output = "")
    {
        output += _request.ToString() + string.Join(" ", _logger.Invocations.SelectMany(i => i.Arguments).Select(a => a?.ToString()));
        foreach (var secret in new[] { Current.Trim(), New.Trim(), Token, ResponseSecret, "app-secret-canary" })
            output.Should().NotContain(secret);
    }

    private static HttpResponseMessage Reply(int status, string body) => new((HttpStatusCode)status)
    {
        Content = new StringContent(body)
    };

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        private int _calls;
        public int Calls => _calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref _calls);
            return send(request, ct);
        }
    }

    private sealed class FailingContent(Func<CancellationToken, Task> write) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => write(default);
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken ct) => write(ct);
        protected override bool TryComputeLength(out long length) { length = 0; return false; }
    }
}
