using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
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
    public async Task Session_IsAnonymous_AndNotCached()
    {
        using var response = await Browser().GetAsync("/api/console/auth/session");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.GetProperty("data").GetProperty("authenticated").GetBoolean());
    }

    [Fact]
    public async Task SignIn_WithoutConsoleApplication_LandsOnConsolePage()
    {
        using var response = await Browser().GetAsync("/api/console/auth/start?returnUrl=%2Fconsole%2F");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/console/?authError=unavailable", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task ConsoleRoutes_DoNotAcceptEndUserBearer()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/console/auth/session");
        request.Headers.Add("Authorization", "Bearer " + TestAuthHandler.AuthenticationScheme);

        using var response = await Browser().SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
