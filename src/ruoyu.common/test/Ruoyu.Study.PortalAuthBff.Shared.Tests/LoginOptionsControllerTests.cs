using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Moq;
using Ruoyu.Study.PortalAuthBff.Shared.Controllers;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using Ruoyu.Study.PortalAuthBff.Shared.Tests.TestInfrastructure;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

public sealed class LoginOptionsControllerTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RealSharedRouteHasExactSafeContractAndNoStoreAsync(bool available)
    {
        using var factory = new CustomWebApplicationFactory();
        using var configured = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddHttpClient(IdentityLoginOptionsClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => new Handler(available))));
        using var client = configured.CreateClient();
        using var response = await client.GetAsync("/API/AUTH/LOGIN-OPTIONS/?appId=forged&authority=https://attacker.invalid");
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        response.StatusCode.Should().Be(available ? HttpStatusCode.OK : HttpStatusCode.BadGateway);
        json.EnumerateObject().Select(x => x.Name).Should().BeEquivalentTo(available
            ? new[] { "passwordEnabled", "smsLoginEnabled" } : new[] { "success", "code", "message" });
        if (available) json.GetProperty("smsLoginEnabled").GetBoolean().Should().BeFalse();
        else
        {
            json.GetProperty("success").GetBoolean().Should().BeFalse();
            json.GetProperty("code").GetString().Should().Be("LOGIN_OPTIONS_UNAVAILABLE");
            json.GetProperty("message").GetString().Should().Be("暂时无法获取登录方式，请使用账号密码登录");
        }
        factory.MockRoleStore.VerifyNoOtherCalls(); factory.MockStudentClient.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ControllerCancellationTakesPrecedenceBeforeAndAfterClientAsync(bool before)
    {
        using var caller = new CancellationTokenSource();
        var client = new Mock<IIdentityLoginOptionsClient>(MockBehavior.Strict);
        client.Setup(x => x.GetAsync(caller.Token)).Returns(() =>
        { caller.Cancel(); return Task.FromResult<IdentityLoginOptions?>(new(true, true)); });
        if (before) caller.Cancel();
        var act = () => new LoginOptionsController(client.Object).GetAsync(caller.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
        client.Verify(x => x.GetAsync(caller.Token), before ? Times.Never() : Times.Once());
    }

    private sealed class Handler(bool available) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(available ? HttpStatusCode.OK : HttpStatusCode.Unauthorized)
            { Content = new StringContent(available ? "{\"passwordEnabled\":true,\"smsLoginEnabled\":false}" : "private-response-canary") });
    }
}
