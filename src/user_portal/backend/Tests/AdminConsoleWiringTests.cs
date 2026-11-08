using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Ruoyu.Study.AdminConsole.Testing;
using Xunit;

namespace WebApi.Tests;

/// <summary>
/// User Portal hosts the administration console beside its end-user API (ADR-0030). The
/// sign-in flow itself is covered by Ruoyu.Study.AdminConsole.Shared.Tests; these tests pin
/// the Portal's wiring with no console application configured.
/// </summary>
public sealed class AdminConsoleWiringTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public AdminConsoleWiringTests(CustomWebApplicationFactory factory) => _factory = factory;

    private HttpClient Browser() => _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Fact]
    public async Task Session_WithoutAllowedNetworks_IsUnavailableAndNotCached()
    {
        using var response = await Browser().GetAsync("/api/console/auth/session");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("sign_in_unavailable", body.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task SignIn_WithoutAllowedNetworks_DoesNotStartLogin()
    {
        using var response = await Browser().GetAsync("/api/console/auth/start?returnUrl=%2Fconsole%2F");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task ConsoleRoutes_DoNotAcceptEndUserBearer()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/console/auth/session");
        request.Headers.Add("Authorization", "Bearer " + TestAuthHandler.AuthenticationScheme);

        using var response = await Browser().SendAsync(request);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task ExplicitNetwork_RetainsTheSessionAndBearerBoundary()
    {
        using var factory = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddConsoleTestNetwork()));
        using var browser = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var session = await browser.GetAsync("/api/console/auth/session");
        Assert.Equal(HttpStatusCode.OK, session.StatusCode);
        Assert.False((await session.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("authenticated").GetBoolean());
        using var start = await browser.GetAsync("/api/console/auth/start?returnUrl=%2Fconsole%2F");
        Assert.Equal("/console/?authError=unavailable", start.Headers.Location!.OriginalString);
        browser.DefaultRequestHeaders.Authorization = new("Bearer", TestAuthHandler.AuthenticationScheme);
        using var bearer = await browser.GetAsync("/api/console/auth/session");
        Assert.Equal(HttpStatusCode.Unauthorized, bearer.StatusCode);
    }
}
