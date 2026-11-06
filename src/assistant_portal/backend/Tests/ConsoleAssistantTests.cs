using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Ruoyu.Study.AdminConsole.Testing;
using Ruoyu.Study.MistakeBff.HttpClients;
using AssistantWebApi.Database;
using Xunit;

namespace AssistantWebApi.Tests;

/// <summary>
/// The Assistant Portal administration console (ADR-0030): everything under /assistant/api/console,
/// assistant administration against an in-memory database and a faked Identity gateway.
/// </summary>
public sealed class ConsoleAssistantTests : IDisposable
{
    private const string Account = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";

    private readonly ConsoleFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task SignIn_LivesUnderTheAssistantPrefix()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var start = await client.GetAsync("/assistant/api/console/auth/start?returnUrl=%2Fassistant%2Fconsole%2F");
        using var rootStart = await client.GetAsync("/api/console/auth/start?returnUrl=%2Fassistant%2Fconsole%2F");

        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        Assert.Equal("/assistant/console/?authError=unavailable", start.Headers.Location!.OriginalString);
        Assert.NotEqual(HttpStatusCode.Redirect, rootStart.StatusCode);
    }

    [Fact]
    public async Task ConsoleRoutes_RejectAnonymousAndEndUserBearer()
    {
        using var anonymous = await _factory.CreateClient().GetAsync("/assistant/api/console/assistants");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/assistant/api/console/assistants");
        request.Headers.Add("Authorization", "Bearer some-assistant-token");
        using var bearer = await _factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal("unauthorized", (await Body(anonymous)).GetProperty("errorCode").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, bearer.StatusCode);
    }

    [Fact]
    public async Task Grant_ListSetSubjects_AndRevoke()
    {
        _factory.Identity.Respond = _ => Json(new[] { new { userId = Account, username = "li.zhujiao", displayName = "李助教", phone = "13800000009", isActive = true } });

        using (var grant = await Admin(HttpMethod.Post, "/assistant/api/console/assistants", new { userId = Account.ToUpperInvariant(), subjects = new[] { 2, 2, 4 } }))
        {
            Assert.Equal(HttpStatusCode.OK, grant.StatusCode);
            var assistant = (await Body(grant)).GetProperty("data");
            Assert.Equal(Account, assistant.GetProperty("userId").GetString());
            Assert.Equal("13800000009", assistant.GetProperty("phone").GetString());
            Assert.Equal([2, 4], assistant.GetProperty("subjects").EnumerateArray().Select(s => s.GetInt32()));
        }
        Assert.Equal("test-app-secret", _factory.Identity.Requests.Single().Headers["X-Admin-AppSecret"]);

        using (var again = await Admin(HttpMethod.Post, "/assistant/api/console/assistants", new { userId = Account, subjects = new[] { 1 } }))
            Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        using (var list = await Admin(HttpMethod.Get, "/assistant/api/console/assistants?keyword=13800000009"))
            Assert.Equal(1, (await Body(list)).GetProperty("data").GetProperty("total").GetInt32());

        using (var subjects = await Admin(HttpMethod.Put, $"/assistant/api/console/assistants/{Account}/subjects", new { subjects = new[] { 9 } }))
            Assert.Equal([9], (await Body(subjects)).GetProperty("data").GetProperty("subjects").EnumerateArray().Select(s => s.GetInt32()));

        using (var revoke = await Admin(HttpMethod.Delete, $"/assistant/api/console/assistants/{Account}"))
            Assert.Equal(HttpStatusCode.OK, revoke.StatusCode);
        using (var gone = await Admin(HttpMethod.Delete, $"/assistant/api/console/assistants/{Account}"))
            Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Fact]
    public async Task Grant_LinksALegacyPhoneAssistant_AndRefusesAPhoneTakenByAnother()
    {
        var store = _factory.Services.GetRequiredService<AssistantDbService>();
        store.AddAssistant("13800000009", [1], "老李");
        _factory.Identity.Respond = _ => Json(new[] { new { userId = Account, username = "wang", displayName = "李助教", phone = "13800000009", isActive = true } });

        using (var linked = await Admin(HttpMethod.Post, "/assistant/api/console/assistants", new { userId = Account, subjects = new[] { 2 } }))
        {
            Assert.Equal(HttpStatusCode.OK, linked.StatusCode);
            Assert.Equal([2], (await Body(linked)).GetProperty("data").GetProperty("subjects").EnumerateArray().Select(s => s.GetInt32()));
        }
        Assert.Equal(Account, store.GetByPhone("13800000009")!.UserId);
        Assert.True(store.GetByPhone("13800000009")!.IsActive);

        const string other = "cccccccc-cccc-cccc-cccc-cccccccccccc";
        _factory.Identity.Respond = _ => Json(new[] { new { userId = other, username = "x", phone = "13800000009", isActive = true } });
        using var taken = await Admin(HttpMethod.Post, "/assistant/api/console/assistants", new { userId = other, subjects = new[] { 2 } });
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal("phone_in_use", (await Body(taken)).GetProperty("errorCode").GetString());
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("inactive")]
    [InlineData("no-phone")]
    [InlineData("identity-down")]
    public async Task Grant_NeedsAnActiveAccountWithAPhone(string case_)
    {
        _factory.Identity.Respond = _ => case_ switch
        {
            "missing" => Json(Array.Empty<object>()),
            "inactive" => Json(new[] { new { userId = Account, phone = "13800000009", isActive = false } }),
            "no-phone" => Json(new[] { new { userId = Account, phone = "", isActive = true } }),
            _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
        };

        using var response = await Admin(HttpMethod.Post, "/assistant/api/console/assistants", new { userId = Account, subjects = new[] { 2 } });

        Assert.Equal(case_ == "identity-down" ? HttpStatusCode.BadGateway : HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(_factory.Services.GetRequiredService<AssistantDbService>().GetByUserId(Account));
    }

    [Fact]
    public async Task RevokeByPhone_OnlyRemovesAssistantsWithoutAnAccount()
    {
        var store = _factory.Services.GetRequiredService<AssistantDbService>();
        store.AddAssistant("13800000001", [1]);
        store.AddAssistantByUserId(Account, [2], "13800000002");

        using var linked = await Admin(HttpMethod.Delete, "/assistant/api/console/assistants/by-phone/13800000002");
        using var legacy = await Admin(HttpMethod.Delete, "/assistant/api/console/assistants/by-phone/13800000001");

        Assert.Equal(HttpStatusCode.Conflict, linked.StatusCode);
        Assert.Equal(HttpStatusCode.OK, legacy.StatusCode);
        Assert.Null(store.GetByPhone("13800000001"));
        Assert.NotNull(store.GetByUserId(Account));
    }

    [Fact]
    public async Task SubjectsAndRevoke_UseTheStoredSpellingOfTheAccountId()
    {
        var stored = Account.ToUpperInvariant();
        _factory.Services.GetRequiredService<AssistantDbService>().AddAssistantByUserId(stored, [2], "13800000003");

        using var subjects = await Admin(HttpMethod.Put, $"/assistant/api/console/assistants/{stored}/subjects", new { subjects = new[] { 5 } });
        using var revoke = await Admin(HttpMethod.Delete, $"/assistant/api/console/assistants/{stored}");

        Assert.Equal(HttpStatusCode.OK, subjects.StatusCode);
        Assert.Equal(HttpStatusCode.OK, revoke.StatusCode);
    }

    [Fact]
    public async Task List_FillsMissingNamesFromSignaCore_AndRejectsAnUnknownSubject()
    {
        _factory.Services.GetRequiredService<AssistantDbService>().AddAssistantByUserId(Account, [2], "13800000004");
        _factory.Identity.Respond = _ => Json(new[] { new { userId = Account, username = "wang", displayName = "李助教", phone = "13800000004" } });

        using var list = await Admin(HttpMethod.Get, "/assistant/api/console/assistants");
        using var bad = await Admin(HttpMethod.Get, "/assistant/api/console/assistants?subject=12");

        Assert.Equal("李助教", (await Body(list)).GetProperty("data").GetProperty("items")[0].GetProperty("username").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task AccountSearch_ReportsIdentityOutage()
    {
        _factory.Identity.Respond = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

        using var response = await Admin(HttpMethod.Get, "/assistant/api/console/identity-accounts?keyword=wang");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("identity_unavailable", (await Body(response)).GetProperty("errorCode").GetString());
    }

    [Theory]
    [InlineData("not-a-guid", "[2]")]
    [InlineData(Account, "[]")]
    [InlineData(Account, "[10]")]
    public async Task Grant_ChecksInput(string userId, string subjects)
    {
        using var response = await Admin(HttpMethod.Post, "/assistant/api/console/assistants",
            new { userId, subjects = JsonSerializer.Deserialize<int[]>(subjects) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_factory.Identity.Requests);
    }

    [Fact]
    public async Task AccountSearch_MarksExistingAssistants()
    {
        _factory.Identity.Respond = r => r.RequestUri!.AbsolutePath.EndsWith("/batch")
            ? Json(new[] { new { userId = Account, username = "wang", phone = "13800000005", isActive = true } })
            : Json(new { items = new[] { new { userId = Account, username = "wang", phone = "138" } }, total = 1 });
        using (await Admin(HttpMethod.Post, "/assistant/api/console/assistants", new { userId = Account, subjects = new[] { 2 } })) { }

        using var response = await Admin(HttpMethod.Get, "/assistant/api/console/identity-accounts?keyword=wang");

        Assert.True((await Body(response)).GetProperty("data").GetProperty("items")[0].GetProperty("isAssistant").GetBoolean());
    }

    private async Task<HttpResponseMessage> Admin(HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, path).AsAdmin();
        if (body is not null) request.Content = JsonContent.Create(body);
        return await _factory.CreateClient().SendAsync(request);
    }

    private static async Task<JsonElement> Body(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    private static HttpResponseMessage Json(object body)
        => new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };

    private sealed class ConsoleFactory : WebApplicationFactory<Program>
    {
        public RecordingHandler Identity { get; } = new();

        public ConsoleFactory()
        {
            Environment.SetEnvironmentVariable("IdentityService__AppId", "test-app-id");
            Environment.SetEnvironmentVariable("IdentityService__AppSecret", "test-app-secret");
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            var databaseName = $"assistant_console_{Guid.NewGuid():N}";
            builder.ConfigureTestServices(services =>
            {
                services.AddHttpClient("IdentityService").ConfigurePrimaryHttpMessageHandler(() => Identity);
                services.RemoveAll(typeof(IStudentHttpClient));
                services.AddSingleton(new Mock<IStudentHttpClient>().Object);
                services.RemoveAll(typeof(IMistakeHttpClient));
                services.AddSingleton(new Mock<IMistakeHttpClient>().Object);
                services.RemoveAll<DbContextOptions<AssistantDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<AssistantDbContext>>();
                services.AddDbContext<AssistantDbContext>(options => options.UseInMemoryDatabase(databaseName));
                services.AddConsoleTestSession();
            });
        }
    }
}
