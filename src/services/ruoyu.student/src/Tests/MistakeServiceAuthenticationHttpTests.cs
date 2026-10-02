using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Moq;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class MistakeServiceAuthenticationHttpTests
{
    private static readonly (HttpMethod Method, string Path, string Scope)[] Routes =
    [
        (HttpMethod.Get, "/api/uploads/processing/scan?pageSize=10", "uploads.scan"),
        (HttpMethod.Post, "/api/students/student-1/uploads/returned", "uploads.return"),
        (HttpMethod.Get, "/api/uploads/returned/operation-1", "uploads.return"),
        (HttpMethod.Post, "/api/uploads/11111111-1111-1111-1111-111111111111/remove-processed", "uploads.remove"),
        (HttpMethod.Get, "/api/integrations/mistake/accounts/11111111-1111-1111-1111-111111111111/students", "accounts.read"),
        (HttpMethod.Put, "/api/integrations/mistake/uploads/11111111-1111-1111-1111-111111111111/snapshots/22222222-2222-2222-2222-222222222222", "uploads.snapshot"),
        (HttpMethod.Get, "/api/integrations/mistake/uploads/11111111-1111-1111-1111-111111111111/snapshots/22222222-2222-2222-2222-222222222222", "uploads.snapshot")
    ];

    [Theory]
    [InlineData("anonymous")]
    [InlineData("user")]
    [InlineData("subject")]
    [InlineData("issuer")]
    [InlineData("audience")]
    [InlineData("kid")]
    [InlineData("missing-kid")]
    [InlineData("signature")]
    [InlineData("none")]
    [InlineData("HS256")]
    [InlineData("expired")]
    [InlineData("future")]
    [InlineData("future-iat")]
    [InlineData("missing-iat")]
    [InlineData("missing-nbf")]
    [InlineData("missing-exp")]
    [InlineData("long-ttl")]
    [InlineData("invalid-iat")]
    [InlineData("malformed")]
    public async Task EveryIntegrationRouteRejectsUntrustedTokensBeforeBusinessAccessAsync(string variant)
    {
        await using var fixture = await Fixture.CreateAsync();
        foreach (var route in Routes)
        {
            using var request = Request(route.Method, route.Path);
            var token = variant == "anonymous" ? null : fixture.Token(route.Scope, variant);
            if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await fixture.Client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal(0, fixture.BusinessCalls);
        }
    }

    [Fact]
    public async Task EveryIntegrationRouteRequiresItsExplicitScopeAsync()
    {
        await using var fixture = await Fixture.CreateAsync();
        foreach (var route in Routes)
        {
            using var request = Request(route.Method, route.Path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", fixture.Token("other.scope"));
            using var response = await fixture.Client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal(0, fixture.BusinessCalls);
            using var proof = Request(HttpMethod.Get, "/proof/" + route.Scope);
            proof.Headers.Authorization = new AuthenticationHeaderValue("Bearer", fixture.Token(route.Scope));
            using var allowed = await fixture.Client.SendAsync(proof);
            Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
        }
    }

    [Fact]
    public async Task CompatibilityWindowKeepsOldRoutesAndPortalAccountsWhileDedicatedAccountsStayProtectedAsync()
    {
        await using var fixture = await Fixture.CreateAsync(strict: false);
        using var scan = await fixture.Client.GetAsync(Routes[0].Path);
        Assert.Equal(HttpStatusCode.OK, scan.StatusCode);
        using var portal = await fixture.Client.GetAsync("/api/accounts/11111111-1111-1111-1111-111111111111/students");
        Assert.Equal(HttpStatusCode.OK, portal.StatusCode);
        using var dedicated = await fixture.Client.GetAsync(Routes[4].Path);
        Assert.Equal(HttpStatusCode.Unauthorized, dedicated.StatusCode);
        using var health = await fixture.Client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.NoContent, health.StatusCode);
        await using var unconfigured = await Fixture.CreateAsync(strict: false, keys: []);
        using var unavailable = await unconfigured.Client.GetAsync(Routes[4].Path);
        Assert.Equal(HttpStatusCode.Unauthorized, unavailable.StatusCode);
        Assert.Equal(0, unconfigured.BusinessCalls);
    }

    [Fact]
    public async Task PublicKeyOverlapWithdrawalAndRollbackUseFixedStartupTrustAsync()
    {
        await using var keys = new KeyFiles();
        var old = keys.Token("uploads.scan", "old");
        var next = keys.Token("uploads.scan", "next");
        foreach (var (ring, oldStatus, nextStatus) in new[]
        {
            (new[] { "old", "next" }, HttpStatusCode.NoContent, HttpStatusCode.NoContent),
            (new[] { "next" }, HttpStatusCode.Unauthorized, HttpStatusCode.NoContent),
            (new[] { "old" }, HttpStatusCode.NoContent, HttpStatusCode.Unauthorized)
        })
        {
            await using var fixture = await Fixture.CreateAsync(keys: ring, keyFiles: keys);
            foreach (var (token, status) in new[] { (old, oldStatus), (next, nextStatus) })
            {
                using var request = Request(HttpMethod.Get, "/proof/uploads.scan");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                using var response = await fixture.Client.SendAsync(request);
                Assert.Equal(status, response.StatusCode);
            }
        }
    }

    [Fact]
    public void InvalidTrustFailsStartupWithOnlyConfigurationKeys()
    {
        using var keys = new KeyFiles();
        var baseline = keys.Configuration(["old"], true);
        foreach (var mutation in new Action<Dictionary<string, string?>>[]
        {
            values => values["Student:Integration:Mistake:RequireAuthentication"] = "invalid",
            values => values["Student:Integration:Mistake:SourceSnapshots:Enabled"] = "invalid",
            values => { values["Student:Integration:Mistake:RequireAuthentication"] = "false"; values["Student:Integration:Mistake:SourceSnapshots:Enabled"] = "true"; values.Remove("Student:Integration:Mistake:PublicKeys:0:KeyId"); values.Remove("Student:Integration:Mistake:PublicKeys:0:PublicKeyPath"); },
            values => values["Student:Integration:Mistake:Issuer"] = "",
            values => values["Student:Integration:Mistake:Audience"] = " ",
            values => values["Student:Integration:Mistake:Subject"] = "",
            values => values["Student:Integration:Mistake:PublicKeys:0:PublicKeyPath"] = "missing-secret-path",
            values => values["Student:Integration:Mistake:PublicKeys:0:PublicKeyPath"] = keys.PrivatePath,
            values => values["Student:Integration:Mistake:PublicKeys:0:PublicKeyPath"] = keys.WeakPath,
            values => values["Student:Integration:Mistake:PrivateKeyPath"] = keys.PrivatePath,
            values => { values["Student:Integration:Mistake:PublicKeys:1:KeyId"] = "old"; values["Student:Integration:Mistake:PublicKeys:1:PublicKeyPath"] = keys.PublicPath("old"); },
            values => { values.Remove("Student:Integration:Mistake:PublicKeys:0:KeyId"); values.Remove("Student:Integration:Mistake:PublicKeys:0:PublicKeyPath"); }
        })
        {
            var values = new Dictionary<string, string?>(baseline);
            mutation(values);
            var error = Assert.Throws<InvalidOperationException>(() => MistakeIntegrationTrust.Read(new ConfigurationBuilder().AddInMemoryCollection(values).Build()));
            Assert.StartsWith(MistakeIntegrationTrust.Section, error.Message);
            Assert.DoesNotContain(keys.Directory, error.ToString());
            Assert.DoesNotContain("BEGIN", error.ToString());
        }
    }

    private static HttpRequestMessage Request(HttpMethod method, string path) => new(method, path)
    {
        Content = method == HttpMethod.Post ? new StringContent("{\"imageEntries\":[{\"path\":\"uploads/canary\",\"type\":\"mistake\"}],\"imagePaths\":[\"uploads/canary\"],\"operationId\":\"operation-1\"}", Encoding.UTF8, "application/json") : null
    };

    private sealed class KeyFiles : IDisposable, IAsyncDisposable
    {
        public string Directory { get; } = Path.Combine(Path.GetTempPath(), "student-service-auth-" + Guid.NewGuid().ToString("N"));
        private readonly Dictionary<string, RSA> _rsa = new() { ["old"] = RSA.Create(2048), ["next"] = RSA.Create(2048) };
        public string PrivatePath => Path.Combine(Directory, "private.pem");
        public string WeakPath => Path.Combine(Directory, "weak.pem");
        public string PublicPath(string kid) => Path.Combine(Directory, kid + ".pem");
        public KeyFiles()
        {
            System.IO.Directory.CreateDirectory(Directory);
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(Directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            foreach (var key in _rsa) File.WriteAllText(PublicPath(key.Key), key.Value.ExportSubjectPublicKeyInfoPem());
            File.WriteAllText(PrivatePath, _rsa["old"].ExportPkcs8PrivateKeyPem());
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(PrivatePath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            using var weak = RSA.Create(1024);
            File.WriteAllText(WeakPath, weak.ExportSubjectPublicKeyInfoPem());
        }
        public Dictionary<string, string?> Configuration(string[] kids, bool strict)
        {
            var values = new Dictionary<string, string?> { [MistakeIntegrationTrust.Section + ":RequireAuthentication"] = strict.ToString() };
            for (var index = 0; index < kids.Length; index++)
            {
                values[$"{MistakeIntegrationTrust.Section}:PublicKeys:{index}:KeyId"] = kids[index];
                values[$"{MistakeIntegrationTrust.Section}:PublicKeys:{index}:PublicKeyPath"] = PublicPath(kids[index]);
            }
            return values;
        }
        public string Token(string scope, string kid = "old", string variant = "valid")
        {
            if (variant == "malformed") return "malformed.canary.token";
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var payload = new JwtPayload { ["iss"] = "urn:ruoyu:mistake", ["aud"] = "urn:ruoyu:student-integration", ["sub"] = "ruoyu.mistake", ["scope"] = scope, ["iat"] = now, ["nbf"] = now, ["exp"] = now + 60 };
            switch (variant)
            {
                case "user": payload["sub"] = Guid.NewGuid().ToString(); payload["role"] = "admin"; break;
                case "subject": payload["sub"] = "other.service"; break;
                case "issuer": payload["iss"] = "urn:other"; break;
                case "audience": payload["aud"] = "urn:other"; break;
                case "expired": payload["iat"] = now - 70; payload["nbf"] = now - 70; payload["exp"] = now - 10; break;
                case "future": payload["iat"] = now + 20; payload["nbf"] = now + 20; payload["exp"] = now + 60; break;
                case "future-iat": payload["iat"] = now + 20; break;
                case "missing-iat": payload.Remove("iat"); break;
                case "missing-nbf": payload.Remove("nbf"); break;
                case "missing-exp": payload.Remove("exp"); break;
                case "long-ttl": payload["exp"] = now + 61; break;
                case "invalid-iat": payload["iat"] = "not-a-time"; break;
            }
            var credentials = variant switch
            {
                "none" => null,
                "HS256" => new SigningCredentials(new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32)), SecurityAlgorithms.HmacSha256),
                _ => new SigningCredentials(new RsaSecurityKey(_rsa[variant == "signature" ? "next" : kid]) { KeyId = kid }, SecurityAlgorithms.RsaSha256)
            };
            var header = new JwtHeader(credentials);
            if (variant == "kid") header["kid"] = "unknown";
            if (variant == "missing-kid") header.Remove("kid");
            return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(header, payload));
        }
        public void Dispose() { foreach (var key in _rsa.Values) key.Dispose(); System.IO.Directory.Delete(Directory, true); }
        public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly WebApplication _app;
        private readonly KeyFiles _keys;
        private readonly bool _ownsKeys;
        private readonly List<Mock> _mocks;
        public HttpClient Client { get; }
        public int BusinessCalls => _mocks.Sum(mock => mock.Invocations.Count);
        private Fixture(WebApplication app, KeyFiles keys, bool ownsKeys, List<Mock> mocks, HttpClient client)
        { _app = app; _keys = keys; _ownsKeys = ownsKeys; _mocks = mocks; Client = client; }
        public string Token(string scope, string variant = "valid") => _keys.Token(scope, variant: variant);
        public static async Task<Fixture> CreateAsync(bool strict = true, string[]? keys = null, KeyFiles? keyFiles = null)
        {
            var materials = keyFiles ?? new KeyFiles();
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production", ContentRootPath = materials.Directory });
            builder.Logging.ClearProviders();
            builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
            builder.Services.AddMistakeIntegrationAuthentication(new ConfigurationBuilder().AddInMemoryCollection(materials.Configuration(keys ?? ["old"], strict)).Build());
            var mocks = new List<Mock>();
            void Register<T>() where T : class { var mock = new Mock<T>(); mocks.Add(mock); builder.Services.AddSingleton(mock.Object); }
            var records = new Mock<IImageUploadRecordRepository>();
            records.Setup(repo => repo.GetDatabaseTimeAsync(It.IsAny<CancellationToken>())).ReturnsAsync(DateTimeOffset.UtcNow);
            records.Setup(repo => repo.ScanProcessingAsync(It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset?>(), It.IsAny<Guid?>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
            builder.Services.AddSingleton(records.Object); mocks.Add(records);
            var mappings = new Mock<IStudentUserMappingRepository>();
            mappings.Setup(repo => repo.GetByUserIdAsync(It.IsAny<string>())).ReturnsAsync([]);
            builder.Services.AddSingleton(mappings.Object); mocks.Add(mappings);
            Register<IStudentProfileRepository>(); Register<IStudentOpenSubjectRepository>(); Register<IImageFingerprintRepository>();
            Register<IUploadRecordRemovalTombstoneRepository>(); Register<IReturnedRecordOperationRepository>();
            Register<IUploadSourceSnapshotRepository>(); Register<IUnitOfWork>(); Register<IOssService>(); Register<IUploadAnalysisQueue>();
            builder.Services.AddScoped<StudentProfileDomainService>(); builder.Services.AddScoped<StudentUserMappingDomainService>();
            builder.Services.AddScoped<StudentOpenSubjectDomainService>(); builder.Services.AddScoped<ImageUploadDomainService>();
            builder.Services.AddSingleton<ISourceObjectProtection>(new global::Ruoyu.Study.Student.Domain.Tests.TestSourceObjectProtection());
            builder.Services.AddScoped<ProcessingUploadScanService>();
            var app = builder.Build(); app.UseAuthentication(); app.UseAuthorization();
            app.MapStudentHttpEndpoints(); app.MapImageUploadHttpEndpoints(); app.MapSourceSnapshotHttpEndpoints();
            foreach (var scope in Routes.Select(route => route.Scope).Distinct())
                app.MapGet("/proof/" + scope, () => Microsoft.AspNetCore.Http.Results.NoContent()).RequireMistakeScope(app.Services, scope, true);
            app.MapGet("/health", () => Microsoft.AspNetCore.Http.Results.NoContent());
            await app.StartAsync();
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            return new Fixture(app, materials, keyFiles is null, mocks, new HttpClient { BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(5) });
        }
        public async ValueTask DisposeAsync() { Client.Dispose(); await _app.DisposeAsync(); if (_ownsKeys) _keys.Dispose(); }
    }
}
