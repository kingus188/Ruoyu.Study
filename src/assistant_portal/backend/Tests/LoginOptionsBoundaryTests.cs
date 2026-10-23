using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Moq;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using Xunit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using AssistantWebApi.Database;

namespace AssistantWebApi.Tests;

public sealed class LoginOptionsBoundaryTests
{
    [Theory]
    [InlineData("Disabled", false)]
    [InlineData("ManualApproval", true)]
    [InlineData("AutoProvision", true)]
    public async Task AnonymousRealRouteUsesOnlyConfiguredApplicationAndExactBooleansAsync(string mode, bool sms)
    {
        using var factory = new OptionsFactory();
        using var client = factory.CreateClient();
        factory.Handler.Body = $"{{\"passwordEnabled\":true,\"smsLoginEnabled\":{sms.ToString().ToLowerInvariant()}}}";
        foreach (var path in new[] { "/api/auth/login-options", "/API/AUTH/LOGIN-OPTIONS/" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path + "?appId=forged&authority=https://attacker.invalid&mode=" + mode)
            {
                Content = new StringContent("{\"appId\":\"forged\",\"authority\":\"https://attacker.invalid\"}", Encoding.UTF8, "application/json")
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "caller-bearer-canary");
            request.Headers.Add("Cookie", "caller=cookie-canary");
            request.Headers.Add("X-Admin-AppId", "forged-app");
            request.Headers.Add("X-Admin-AppSecret", "forged-secret");
            request.Headers.Add("baggage", "private=caller-canary");
            using var response = await client.SendAsync(request);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Headers.CacheControl!.NoStore.Should().BeTrue();
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.EnumerateObject().Select(x => x.Name).Should().BeEquivalentTo("passwordEnabled", "smsLoginEnabled");
            body.GetProperty("passwordEnabled").GetBoolean().Should().BeTrue();
            body.GetProperty("smsLoginEnabled").GetBoolean().Should().Be(sms);
        }
        factory.Handler.Calls.Should().Be(2);
        factory.Students.VerifyNoOtherCalls();
        factory.Roles.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(401, "private-response-canary")]
    [InlineData(404, "private-response-canary")]
    [InlineData(429, "private-response-canary")]
    [InlineData(307, "private-response-canary")]
    [InlineData(200, "<html>private-response-canary</html>")]
    [InlineData(200, "{\"passwordEnabled\":true}")]
    public async Task ProviderFailuresHaveSameSafeNoStoreResponseAsync(int status, string body)
    {
        using var factory = new OptionsFactory();
        using var client = factory.CreateClient();
        factory.Handler.Status = status; factory.Handler.Body = body;
        using var response = await client.GetAsync("/api/auth/login-options");
        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        result.EnumerateObject().Select(x => x.Name).Should().BeEquivalentTo("success", "code", "message");
        result.GetProperty("success").GetBoolean().Should().BeFalse();
        result.GetProperty("code").GetString().Should().Be("LOGIN_OPTIONS_UNAVAILABLE");
        result.GetProperty("message").GetString().Should().Be("暂时无法获取登录方式，请使用账号密码登录");
        factory.Handler.Calls.Should().Be(1);
        factory.Students.VerifyNoOtherCalls(); factory.Roles.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task FreshPolicyIsReadWithoutRestartAndRequestsRemainIndependentAsync()
    {
        using var factory = new OptionsFactory();
        using var client = factory.CreateClient();
        var before = await client.GetFromJsonAsync<IdentityLoginOptions>("/api/auth/login-options");
        before!.SmsLoginEnabled.Should().BeFalse();
        factory.Handler.Body = "{\"passwordEnabled\":true,\"smsLoginEnabled\":true}";
        var results = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => client.GetFromJsonAsync<IdentityLoginOptions>("/api/auth/login-options")));
        results.Should().OnlyContain(x => x == new IdentityLoginOptions(true, true));
        factory.Handler.Calls.Should().Be(4);
        factory.Students.VerifyNoOtherCalls(); factory.Roles.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ValidPasswordLoginStillWorksDuringDiscoveryOutageAsync()
    {
        using var factory = new OptionsFactory();
        using var client = factory.CreateClient();
        factory.Services.GetRequiredService<AssistantDbService>().AddAssistantByUserId("configured-user", []);
        factory.Students.Setup(x => x.FetchAsync("configured-user", It.IsAny<CancellationToken>())).ReturnsAsync([]);
        factory.Handler.Status = 503;
        using var unavailable = await client.GetAsync("/api/auth/login-options");
        unavailable.StatusCode.Should().Be(HttpStatusCode.BadGateway);
        using var login = await client.PostAsJsonAsync("/api/auth/password-login", new { username = "existing-user", password = "synthetic-password" });
        login.StatusCode.Should().Be(HttpStatusCode.OK);
        (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("success").GetBoolean().Should().BeTrue();
        factory.Handler.Calls.Should().Be(1);
        factory.Students.Verify(x => x.FetchAsync("configured-user", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("send-sms-code")]
    [InlineData("sms-login")]
    public async Task StaleEnabledDiscoveryCannotOverrideDirectDisabledActionAsync(string action)
    {
        using var factory = new OptionsFactory();
        using var client = factory.CreateClient();
        var db = factory.Services.GetRequiredService<AssistantDbService>();
        db.AddAssistant("13800138000", [1]);
        var before = JsonSerializer.Serialize(db.GetByPhone("13800138000"));
        factory.Handler.Body = "{\"passwordEnabled\":true,\"smsLoginEnabled\":true}";
        (await client.GetFromJsonAsync<IdentityLoginOptions>("/api/auth/login-options"))!.SmsLoginEnabled.Should().BeTrue();
        factory.ActionBody = "{\"success\":false,\"message\":\"private-body-canary\",\"code\":\"SMS_LOGIN_DISABLED\",\"accessToken\":\"private-token-canary\",\"userInfo\":{\"userId\":\"configured-user\",\"roles\":[\"teacher\",\"assistant\"]}}";
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/" + action + "?appId=forged")
        { Content = JsonContent.Create(new { phone = "13800138000", code = "otp-canary" }) };
        request.Headers.Add("X-Admin-AppId", "forged"); request.Headers.Add("X-Admin-AppSecret", "forged");
        request.Headers.Add("Cookie", "private=caller-cookie");
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.EnumerateObject().Select(x => x.Name).Should().BeEquivalentTo("success", "code", "message");
        body.GetProperty("success").GetBoolean().Should().BeFalse();
        body.GetProperty("code").GetString().Should().Be("SMS_LOGIN_DISABLED");
        body.GetProperty("message").GetString().Should().Be("短信登录已停用，请使用账号密码登录");
        factory.ActionCalls.Should().Be(1); factory.Handler.Calls.Should().Be(1);
        factory.Students.VerifyNoOtherCalls(); factory.Roles.VerifyNoOtherCalls();
        JsonSerializer.Serialize(db.GetByPhone("13800138000")).Should().Be(before);
    }

    [Theory]
    [InlineData("send-sms-code", 200, "{\"success\":false,\"message\":\"legacy\",\"code\":42}", 200)]
    [InlineData("sms-login", 200, "{\"success\":false,\"message\":\"legacy\",\"code\":42}", 200)]
    [InlineData("send-sms-code", 403, "{\"success\":false,\"message\":\"legacy\",\"code\":\"SMS_LOGIN_DISABLED\"}", 200)]
    [InlineData("sms-login", 403, "{\"success\":false,\"message\":\"legacy\",\"code\":\"SMS_LOGIN_DISABLED\"}", 502)]
    [InlineData("password-login", 200, "{\"success\":false,\"message\":\"legacy\",\"code\":\"SMS_LOGIN_DISABLED\"}", 200)]
    [InlineData("send-sms-code", 200, "{\"success\":true,\"code\":\"SMS_LOGIN_DISABLED\"}", 200)]
    public async Task NonDisabledResponsesKeepLegacyStatusAndNeverInitializeAsync(string action, int upstreamStatus, string json, int expected)
    {
        using var factory = new OptionsFactory(); using var client = factory.CreateClient();
        factory.ActionStatus = upstreamStatus; factory.ActionBody = json;
        using var response = await client.PostAsJsonAsync("/api/auth/" + action, new { phone = "13800138000", code = "otp", username = "account", password = "password" });
        ((int)response.StatusCode).Should().Be(expected);
        var text = await response.Content.ReadAsStringAsync(); text.Should().NotContain("SMS_LOGIN_DISABLED");
        if (expected == 200)
        {
            var body = JsonDocument.Parse(text).RootElement;
            body.GetProperty("success").GetBoolean().Should().Be(action == "send-sms-code" && json.Contains("true"));
        }
        factory.ActionCalls.Should().Be(1); factory.Handler.Calls.Should().Be(0);
        factory.Students.VerifyNoOtherCalls(); factory.Roles.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task SessionRefreshIsAnonymousAndUsesOnlyThisPortalApplicationAsync()
    {
        using var factory = new OptionsFactory(); using var client = factory.CreateClient();
        factory.ActionBody = "{\"success\":true,\"accessToken\":\"renewed-access\",\"refreshToken\":\"renewed-refresh\",\"expiresIn\":7200,\"expiresAt\":1900000000,\"userInfo\":{\"userId\":\"configured-user\",\"roles\":[\"teacher\",\"assistant\"]}}";
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh?appId=forged")
        { Content = JsonContent.Create(new { refreshToken = "stored-refresh" }) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "expired-access-canary");
        request.Headers.Add("X-Admin-AppId", "forged"); request.Headers.Add("X-Admin-AppSecret", "forged");
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("accessToken").GetString().Should().Be("renewed-access");
        body.GetProperty("refreshToken").GetString().Should().Be("renewed-refresh");
        factory.ActionCalls.Should().Be(1); factory.Handler.Calls.Should().Be(0);
        factory.Students.VerifyNoOtherCalls(); factory.Roles.VerifyNoOtherCalls();
    }

    private sealed class OptionsFactory : WebApplicationFactory<Program>
    {
        public OptionsHandler Handler { get; } = new();
        public string? ActionBody { get; set; }
        public int ActionStatus { get; set; } = 200;
        public int ActionCalls { get; set; }
        public Mock<IStudentInfoFetcher> Students { get; } = new(MockBehavior.Strict);
        public Mock<IRoleStore> Roles { get; } = new(MockBehavior.Strict);
        private readonly Dictionary<string, string?> _previous = new();
        public OptionsFactory()
        {
            foreach (var pair in new Dictionary<string, string?>
            {
                ["IdentityService__AppId"] = "assistant-app", ["IdentityService__AppSecret"] = "assistant-secret",
                ["IdentityService__Authority"] = "http://identity-options.invalid", ["IdentityService__Issuer"] = "http://identity-options.invalid",
                ["IdentityService__Audience"] = "options-audience", ["IdentityService__RequireHttpsMetadata"] = "false",
                ["IdentityService__AdminAudience"] = "admin-test", ["IdentityService__AdminApiStrictAudience"] = null,
                ["PostgreSql__Host"] = "localhost", ["PostgreSql__Port"] = "5432", ["PostgreSql__Username"] = "postgres",
                ["PostgreSql__Password"] = "synthetic-test-only", ["Database__Name"] = "options_test"
            })
            { _previous[pair.Key] = Environment.GetEnvironmentVariable(pair.Key); Environment.SetEnvironmentVariable(pair.Key, pair.Value); }
        }
        protected override void Dispose(bool disposing)
        { base.Dispose(disposing); foreach (var pair in _previous) Environment.SetEnvironmentVariable(pair.Key, pair.Value); }
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            var databaseName = "options_assistant_" + Guid.NewGuid().ToString("N");
            builder.ConfigureTestServices(services =>
            {
                services.AddHttpClient(IdentityLoginOptionsClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => Handler);
                services.RemoveAll<IStudentInfoFetcher>(); services.AddSingleton(Students.Object);
                services.RemoveAll<IRoleStore>(); services.AddSingleton(Roles.Object);
                services.AddHttpClient("IdentitySmsActions").ConfigurePrimaryHttpMessageHandler(() => new TokenHandler(this));
                services.RemoveAll<DbContextOptions<AssistantDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<AssistantDbContext>>();
                services.AddDbContext<AssistantDbContext>(o => o.UseInMemoryDatabase(databaseName));
                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, o =>
                    o.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(new() { Issuer = "http://identity-options.invalid" }));
            });
        }
    }

    private sealed class OptionsHandler : HttpMessageHandler
    {
        public string Body { get; set; } = "{\"passwordEnabled\":true,\"smsLoginEnabled\":false}";
        public int Status { get; set; } = 200;
        private int _calls;
        public int Calls => _calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref _calls);
            request.RequestUri!.AbsoluteUri.Should().Be("http://identity-options.invalid/api/gateway/auth-capabilities");
            request.Method.Should().Be(HttpMethod.Get); request.Content.Should().BeNull();
            request.Headers.Select(x => x.Key).Should().BeEquivalentTo("X-Admin-AppId", "X-Admin-AppSecret");
            request.Headers.GetValues("X-Admin-AppId").Single().Should().Be("assistant-app");
            request.Headers.GetValues("X-Admin-AppSecret").Single().Should().Be("assistant-secret");
            return Task.FromResult(new HttpResponseMessage((HttpStatusCode)Status) { Content = new StringContent(Body) });
        }
    }
    private sealed class TokenHandler(OptionsFactory factory) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            factory.ActionCalls++;
            request.Headers.Select(x => x.Key).Should().BeEquivalentTo("X-Admin-AppId", "X-Admin-AppSecret");
            request.Headers.GetValues("X-Admin-AppId").Should().Equal("assistant-app");
            request.Headers.GetValues("X-Admin-AppSecret").Should().Equal("assistant-secret");
            if (factory.ActionBody != null)
                return Task.FromResult(new HttpResponseMessage((HttpStatusCode)factory.ActionStatus) { Content = new StringContent(factory.ActionBody) });
            request.RequestUri!.AbsolutePath.Should().Be("/api/auth/token");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new IdentityTokenResponse
            {
                Success = true, AccessToken = "synthetic-access", UserInfo = new() { UserId = "configured-user", AuthMethod = "Password", Roles = ["assistant"] }
            }) });
        }
    }
}
