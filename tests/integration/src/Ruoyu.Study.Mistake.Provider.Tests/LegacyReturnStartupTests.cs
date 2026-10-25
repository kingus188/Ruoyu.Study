using System.Net.Http.Json;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Ruoyu.Study.Mistake.Database;
using Ruoyu.Study.Mistake.Host.Services.Intake;
using Ruoyu.Study.Mistake.Service.Intake;
using System.Net;
using System.Net.Sockets;

namespace Ruoyu.Study.Mistake.Service.Tests;

public sealed class LegacyReturnStartupTests
{
    [Theory]
    [InlineData("maybe", "Mistake:LegacyReturns:Enabled must be true or false")]
    [InlineData("true", "Legacy returns require Student")]
    [InlineData("TRUE", "Legacy returns require Student")]
    public async Task ActualHostRejectsActivationBeforeDatabaseOrObjectInitializationAsync(string flag,string diagnostic)
    {
        var settings=new Dictionary<string,string?>
        {
            ["Mistake__ConfigMode"]="Local",["ConnectionStrings__MistakeLocal"]="invalid",
            ["Mistake__LegacyReturns__Enabled"]=flag,["Mistake__Student__Enabled"]="false"
        };
        foreach(var arguments in new[]{Array.Empty<string>(),new[]{"--upgrade-empty-db"}})
        {
            var result=await LocalBootstrapPostgresTests.RunHostAsync(arguments,settings,includeLocalOss:false);
            Assert.NotEqual(0,result.ExitCode);Assert.Contains(diagnostic,result.Output);
            Assert.DoesNotContain("Database: PostgreSQL",result.Output);Assert.DoesNotContain("OSS: Internal",result.Output);
            Assert.DoesNotContain("Local mode requires ConnectionStrings",result.Output);
        }
    }

    [Theory]
    [InlineData(null)][InlineData("false")]
    public async Task ActualHostDefaultAndFalseStartWithoutReturnWorkerAsync(string? flag)
    {
        await using var f=await SourceIntakeFixture.CreateAsync();
        using var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();var port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
        var settings=new Dictionary<string,string?>
        {
            ["Mistake__ConfigMode"]="Local",["ConnectionStrings__MistakeLocal"]=f.Connection,
            ["Mistake__Http__Port"]=port.ToString(),["Mistake__LegacyReturns__Enabled"]=flag,["Mistake__Student__Enabled"]="false",
            ["UploadPollingWorker__Enabled"]="false"
        };
        var result=await LocalBootstrapPostgresTests.RunHostAsync([],settings,waitForStartup:true);
        Assert.Contains("Mistake database schema verified at target version 13",result.Output);
        Assert.Contains($"Endpoint: HTTP={port}",result.Output);
        Assert.DoesNotContain("LegacyReturnWorker",result.Output);
        Assert.NotNull(typeof(DisabledLegacyReturnService).Assembly.GetType("Ruoyu.Study.Mistake.Host.Services.Intake.LegacyReturnService"));
        Assert.NotNull(typeof(DisabledLegacyReturnService).Assembly.GetType("Ruoyu.Study.Mistake.Host.Services.Intake.LegacyReturnWorker"));
    }

    [Theory]
    [InlineData(null)][InlineData("false")]
    public async Task ActualProductionRegistrationCannotReachEngineOrAdvanceJournalAsync(string? flag)
    {
        await using var f = await SourceIntakeFixture.CreateAsync();
        var fresh = await LegacyReturnPostgresTests.ReadyAsync(f);
        var pending = await LegacyReturnPostgresTests.ReadyAsync(f);
        var journal = new LegacyReturnJournal(f.DatabaseOptions);
        await journal.CreateAsync(pending, f.Actor.ToString(), "Reason", null, 8, 2);
        var before = await FactsAsync(f);
        await using var probe = new LocalBootstrapPostgresTests.RequestProbe();
        using var factory = new ProductionFactory(f, flag, probe.Port);
        using var http = factory.CreateClient();
        using (var scope = factory.Services.CreateScope())
        {
            Assert.IsType<DisabledLegacyReturnService>(scope.ServiceProvider.GetRequiredService<ILegacyReturnService>());
            Assert.Null(scope.ServiceProvider.GetService<LegacyReturnService>());
            Assert.Null(scope.ServiceProvider.GetService<LegacyReturnOptions>());
            Assert.DoesNotContain(scope.ServiceProvider.GetServices<IHostedService>(), s => s.GetType().FullName!.Contains("LegacyReturn", StringComparison.Ordinal));
        }
        var token = new JwtSecurityToken("https://legacy-startup.invalid", "legacy-startup-users",
            [new Claim("sub", f.Actor.ToString()), new Claim("role", "teacher")], DateTime.UtcNow.AddSeconds(-1), DateTime.UtcNow.AddMinutes(1),
            new SigningCredentials(new RsaSecurityKey(f.UserKey), SecurityAlgorithms.RsaSha256));
        http.DefaultRequestHeaders.Authorization = new("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
        foreach (var id in new[] { fresh, pending })
        {
            using var response = await http.PostAsJsonAsync($"/api/mistakes/{id}/review", new { reviewStatus = 3, reviewerId = f.Actor, returnReason = "Reason", grade = 8, subject = 2 });
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.False(json.RootElement.GetProperty("success").GetBoolean());
            Assert.Equal("legacy_returns_disabled", json.RootElement.GetProperty("errorKind").GetString());
        }
        // Observe an entire scan period, rather than infer background behavior from a type name.
        await Task.Delay(TimeSpan.FromSeconds(21));
        Assert.Equal(before, await FactsAsync(f));
        Assert.Equal(0, probe.RequestCount); Assert.Empty(f.Source.Requests);
    }

    [Fact]
    public async Task ActualProductionTrueRegistersEngineAndWorkerWithoutOtherIntakeCapabilitiesAsync()
    {
        await using var f = await SourceIntakeFixture.CreateAsync();
        await using var probe = new LocalBootstrapPostgresTests.RequestProbe();
        var id = await LegacyReturnPostgresTests.ReadyAsync(f);
        var journal = new LegacyReturnJournal(f.DatabaseOptions);
        var op = await journal.CreateAsync(id, f.Actor.ToString(), "Reason", null, 8, 2);
        await journal.ErrorAsync(id, op.OwnerId, op.Fence, "return_receipt_conflict", true);
        var before = await FactsAsync(f);
        using var factory = new ProductionFactory(f, "true", probe.Port);
        using var http = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        Assert.IsType<LegacyReturnService>(scope.ServiceProvider.GetRequiredService<ILegacyReturnService>());
        Assert.True(scope.ServiceProvider.GetRequiredService<LegacyReturnOptions>().Enabled);
        Assert.Single(scope.ServiceProvider.GetServices<IHostedService>().OfType<LegacyReturnWorker>());
        Assert.False(scope.ServiceProvider.GetRequiredService<SourceIntakeOptions>().Enabled);
        Assert.False(scope.ServiceProvider.GetRequiredService<SourceTargetOptions>().Enabled);
        Assert.False(scope.ServiceProvider.GetRequiredService<SourceReturnOptions>().Enabled);
        await Task.Delay(TimeSpan.FromSeconds(21));
        Assert.Equal(before, await FactsAsync(f));
        Assert.Equal(0, probe.RequestCount);
        Assert.Empty(f.Source.Requests);
    }

    private static Task<string> FactsAsync(SourceIntakeFixture f) => f.ScalarAsync<string>("SELECT jsonb_build_object('op',(SELECT jsonb_agg(to_jsonb(t) ORDER BY item_id) FROM legacy_return t),'objects',(SELECT jsonb_agg(to_jsonb(t) ORDER BY item_id,position) FROM legacy_return_object t),'attempts',(SELECT jsonb_agg(to_jsonb(t) ORDER BY attempt_id) FROM legacy_return_attempt t),'items',(SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM mistake_item t),'logs',(SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM process_log t),'practices',(SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM mistake_practice t))::text");

    private sealed class ProductionFactory : WebApplicationFactory<Program>
    {
        private readonly SourceIntakeFixture _fixture;
        private readonly Dictionary<string, string?> _previous;
        internal ProductionFactory(SourceIntakeFixture fixture, string? flag, int probePort)
        {
            _fixture = fixture;
            var settings = new Dictionary<string, string?> {
                ["Mistake__ConfigMode"] = "Local", ["ConnectionStrings__MistakeLocal"] = fixture.Connection,
                ["Mistake__LegacyReturns__Enabled"] = flag, ["Mistake__Student__Enabled"] = "false",
                ["UploadPollingWorker__Enabled"] = "false", ["Mistake__SourceIntake__Enabled"] = "false",
                ["Mistake__SourceTargets__Enabled"] = "false", ["Mistake__SourceReturns__Enabled"] = "false",
                ["Mistake__SourceHandoffs__Enabled"] = "false", ["Mistake__Student__ServiceAuthentication__Enabled"] = "false",
                ["Mistake__Local__Oss__InternalEndpoint"] = $"127.0.0.1:{probePort}", ["Mistake__Local__Oss__InternalSecure"] = "false",
                ["Mistake__Local__Oss__AccessKey"] = "fixture", ["Mistake__Local__Oss__SecretKey"] = "fixture",
                ["Mistake__Local__Oss__BucketName"] = "fixture", ["Mistake__Local__Oss__PublicBaseUrl"] = $"http://127.0.0.1:{probePort}",
                ["IdentityService__Authority"] = "https://legacy-startup.invalid", ["IdentityService__Issuer"] = "https://legacy-startup.invalid",
                ["IdentityService__Audience"] = "legacy-startup-users", ["IdentityService__RequireHttpsMetadata"] = "true",
                ["IdentityService__MistakeApiStrictAuth"] = "true", ["IdentityService__MistakeApiResourceAuth"] = "false"
            };
            if (flag == "true")
            {
                settings["Mistake__Student__Enabled"] = "true";
                settings["IdentityService__MistakeApiResourceAuth"] = "true";
                settings["Mistake__Local__Student__Url"] = fixture.Source.Client!.BaseAddress!.ToString();
                settings["Mistake__Student__ServiceAuthentication__Enabled"] = "true";
                settings["Mistake__Student__ServiceAuthentication__KeyId"] = "fixture";
                settings["Mistake__Student__ServiceAuthentication__PrivateKeyPath"] = fixture.Source.WritePrivateSigningKey();
            }
            _previous = settings.Keys.ToDictionary(k => k, Environment.GetEnvironmentVariable);
            foreach (var (key, value) in settings) Environment.SetEnvironmentVariable(key, value);
        }
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            // Replace only issuer discovery with test-owned signing keys. Production DI,
            // database options, repositories, OSS and the public routes are untouched.
            builder.ConfigureTestServices(services => services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options => {
                var configuration = new OpenIdConnectConfiguration { Issuer = "https://legacy-startup.invalid" };
                configuration.SigningKeys.Add(new RsaSecurityKey(_fixture.UserKey));
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
            }));
        }
        protected override void Dispose(bool disposing)
        {
            try { base.Dispose(disposing); }
            finally { foreach (var (key, value) in _previous) Environment.SetEnvironmentVariable(key, value); }
        }
    }
}
