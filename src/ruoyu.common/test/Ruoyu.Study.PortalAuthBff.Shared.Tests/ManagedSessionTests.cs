using System.Security.Cryptography;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

public sealed class ManagedSessionTests
{
    private static IConfiguration Config() => new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?>
        {
            ["IdentityService:Issuer"] = "https://issuer.example",
            ["IdentityService:AppId"] = "portal",
            ["PortalSession:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            ["ConnectionStrings:PortalSession"] = "Host=localhost"
        }).Build();

    [Fact]
    public void DefaultsToLegacyWithoutAStore()
    {
        using var services = new ServiceCollection().AddPortalSessions(Config()).BuildServiceProvider();
        Assert.Null(services.GetService<PortalSessionManager>());
    }

    [Fact]
    public async Task CredentialsAreBoundToSessionClientAndPurpose()
    {
        await using var store = new PortalSessionStore(Config());
        var id = Guid.NewGuid();
        var cipher = store.Protect(id, "refresh", "credential");
        Assert.Equal("credential", store.Open(id, "portal", "refresh", cipher));
        Assert.ThrowsAny<CryptographicException>(() => store.Open(Guid.NewGuid(), "portal", "refresh", cipher));
        Assert.ThrowsAny<CryptographicException>(() => store.Open(id, "other", "refresh", cipher));
        Assert.ThrowsAny<CryptographicException>(() => store.Open(id, "portal", "access", cipher));
    }

    [Theory]
    [InlineData("https://issuer.example", "same-origin", true)]
    [InlineData("https://issuer.example", "same-site", false)]
    [InlineData("https://other.example", "same-origin", false)]
    public async Task RequiresOriginFetchMetadataAndSingleHandle(string origin, string site, bool expected)
    {
        await using var store = new PortalSessionStore(Config());
        var manager = new PortalSessionManager(store, null!);
        var request = new DefaultHttpContext().Request;
        request.Headers.Origin = origin;
        request.Headers["Sec-Fetch-Site"] = site;
        Assert.False(manager.SameOrigin(request));
        request.Headers[PortalSessionManager.Header] = "managed";
        Assert.Equal(expected, manager.SameOrigin(request));
        Assert.Empty(PortalSessionManager.Browser(request));
        request.Headers.Append(PortalSessionManager.Header, "duplicate");
        Assert.False(manager.SameOrigin(request));
    }
}
