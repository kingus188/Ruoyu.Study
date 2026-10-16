using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Moq;
using Moq.Protected;
using Ruoyu.Study.PortalAuthBff.Shared.Controllers;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using Ruoyu.Study.PortalAuthBff.Shared.Tests.TestInfrastructure;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

public sealed class PasswordChangeControllerTests
{
    private const string ValidBody = "{\"currentPassword\":\"current-canary\",\"newPassword\":\"new-canary\"}";

    [Theory]
    [InlineData(null)]
    [InlineData("Sms")]
    [InlineData("RefreshToken")]
    [InlineData("WeChat")]
    [InlineData("LDAP")]
    [InlineData("password")]
    [InlineData("PASSWORD")]
    [InlineData("other")]
    public async Task ClaimGateRejectsBeforeValidationAndIgnoresForgedFieldsAsync(string? method)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        using var response = await client.SendAsync(Request(Token(method),
            "{\"currentPassword\":null,\"authMethod\":\"Password\",\"userId\":\"another\"}"));
        await AssertResultAsync(response, 403, "PASSWORD_CHANGE_NOT_ALLOWED",
            "仅账号密码登录的用户可以修改密码，请使用账号密码登录后再试");
        VerifyCalls(factory, Times.Never());
    }

    [Fact]
    public async Task AnonymousRequestIsUnauthorizedWithoutCallingIdentityAsync()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        using var response = await client.SendAsync(Request(null));
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        VerifyCalls(factory, Times.Never());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"currentPassword\":null,\"newPassword\":\"x\"}")]
    [InlineData("{\"currentPassword\":\"x\",\"newPassword\":null}")]
    [InlineData("{\"currentPassword\":\"\",\"newPassword\":\"x\"}")]
    [InlineData("{\"currentPassword\":\"x\",\"newPassword\":\"  \"}")]
    [InlineData("{\"currentPassword\":\" \",\"newPassword\":\"x\"}")]
    public async Task MissingAndBlankPasswordsAreBusinessErrorsAsync(string body)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        using var response = await client.SendAsync(Request(Token("Password"), body));
        await AssertResultAsync(response, 400, "PASSWORD_REQUIRED", "请输入当前密码和新密码");
        VerifyCalls(factory, Times.Never());
    }

    [Theory]
    [InlineData("{", "application/json", 400)]
    [InlineData("{\"currentPassword\":42}", "application/json", 400)]
    [InlineData(ValidBody, "text/plain", 415)]
    public async Task BindingErrorsStayUncacheableAndNeverCallIdentityAsync(string body, string mediaType, int expected)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        using var request = Request(Token("Password"), body);
        request.Content = new StringContent(body, Encoding.UTF8, mediaType);
        using var response = await client.SendAsync(request);
        ((int)response.StatusCode).Should().Be(expected);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        VerifyCalls(factory, Times.Never());
    }

    [Theory]
    [InlineData(200, "{\"success\":true}", 200, "PASSWORD_CHANGED", "密码已修改，所有设备都需要重新登录")]
    [InlineData(400, "{\"message\":\"Wrong current password.\"}", 400, "CURRENT_PASSWORD_INCORRECT", "当前密码不正确，多次输错会暂时锁定账号登录")]
    [InlineData(400, "{\"message\":\"Password must contain a number\"}", 400, "NEW_PASSWORD_WEAK", "新密码至少 8 位，且须包含大写字母、小写字母和数字")]
    [InlineData(401, "response-canary", 401, "SESSION_EXPIRED", "登录已失效，请重新登录")]
    [InlineData(503, "response-canary", 502, "PASSWORD_CHANGE_UNAVAILABLE", "暂时无法修改密码，请稍后再试")]
    [InlineData(200, "{\"success\":false}", 502, "PASSWORD_CHANGE_UNAVAILABLE", "暂时无法修改密码，请稍后再试")]
    public async Task MapsDownstreamToFixedEnvelopeAndIgnoresExtraIdentityFieldsAsync(
        int upstream, string upstreamBody, int expected, string code, string message)
    {
        using var factory = new CustomWebApplicationFactory();
        var token = Token("Password");
        factory.MockIdentityHttpHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .Returns<HttpRequestMessage, CancellationToken>(async (request, ct) =>
            {
                request.Headers.Authorization!.Parameter.Should().Be(token);
                using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
                json.RootElement.EnumerateObject().Should().HaveCount(2);
                json.RootElement.GetProperty("currentPassword").GetString().Should().Be("current-canary");
                return new HttpResponseMessage((HttpStatusCode)upstream) { Content = new StringContent(upstreamBody) };
            });
        using var client = factory.CreateClient();
        using var response = await client.SendAsync(Request(token,
            ValidBody[..^1] + ",\"userId\":\"another\",\"username\":\"forged\",\"authMethod\":\"Sms\",\"url\":\"https://wrong.invalid\"}"));
        await AssertResultAsync(response, expected, code, message);
        VerifyCalls(factory, Times.Once());
    }

    [Theory]
    [InlineData("/API/AUTH/CHANGE-PASSWORD")]
    [InlineData("/api/auth/change-password/")]
    public async Task NormalRouteAliasesHaveNoStoreOnEarlyAuthenticationFailureAsync(string path)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        using var request = Request(null);
        request.RequestUri = new Uri(path, UriKind.Relative);
        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        VerifyCalls(factory, Times.Never());
    }

    [Fact]
    public async Task AlreadyCancelledActionPropagatesWithoutCallingClientAsync()
    {
        var mock = new Mock<IIdentityPasswordChangeClient>(MockBehavior.Strict);
        var controller = new PasswordChangeController(mock.Object);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var act = () => controller.ChangeAsync(new PasswordChangeRequest(), cancellation.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
        mock.Invocations.Should().BeEmpty();
    }

    private static HttpRequestMessage Request(string? token, string body = ValidBody)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/change-password")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    private static string Token(string? method)
    {
        var claims = new List<Claim> { new("sub", "authenticated-account") };
        if (method != null) claims.Add(new Claim("auth_method", method));
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(claims: claims));
    }

    private static async Task AssertResultAsync(HttpResponseMessage response, int status, string code, string message)
    {
        ((int)response.StatusCode).Should().Be(status);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        var text = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(text);
        json.RootElement.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("success", "code", "message");
        json.RootElement.GetProperty("success").GetBoolean().Should().Be(status == 200);
        json.RootElement.GetProperty("code").GetString().Should().Be(code);
        json.RootElement.GetProperty("message").GetString().Should().Be(message);
        foreach (var secret in new[] { "current-canary", "new-canary", "response-canary", "forged" }) text.Should().NotContain(secret);
    }

    private static void VerifyCalls(CustomWebApplicationFactory factory, Times times) => factory.MockIdentityHttpHandler.Protected()
        .Verify("SendAsync", times, ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>());
}
