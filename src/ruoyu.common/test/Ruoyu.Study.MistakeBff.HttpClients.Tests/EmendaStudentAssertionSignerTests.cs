using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;

namespace Ruoyu.Study.MistakeBff.HttpClients.Tests;

public sealed class EmendaStudentAssertionSignerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ImportsPrivateKeyOnceAndSignsExactOpaqueIdentityConcurrently(bool der)
    {
        using var fixture = new EmendaSigningFixture();
        if (der) File.WriteAllBytes(fixture.Path, fixture.Key.ExportPkcs8PrivateKey());
        Assert.False(fixture.Options.CanUpload);
        using var signer = new EmendaStudentAssertionSigner(fixture.Options);
        Assert.True(fixture.Options.CanUpload);
        File.Delete(fixture.Path);
        await Task.WhenAll(Enumerable.Range(0, 24).Select(_ => Task.Run(() => fixture.Verify(signer.Sign("Opaque_Student-1"), "Opaque_Student-1"))));
        signer.Dispose();
        var error = Assert.Throws<EmendaFailureException>(() => signer.Sign("Opaque_Student-1"));
        Assert.Equal(503, error.StatusCode);
        Assert.Null(error.InnerException);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" space")]
    [InlineData("a/b")]
    [InlineData("a.b")]
    [InlineData("_student")]
    [InlineData("学生")]
    [InlineData("a\r\nb")]
    [InlineData("1234567890123456789012345678901234567")]
    public void InvalidIdentityNeverProducesAssertion(string student)
    {
        using var fixture = new EmendaSigningFixture();
        using var signer = new EmendaStudentAssertionSigner(fixture.Options);
        Assert.Equal(400, Assert.Throws<EmendaFailureException>(() => signer.Sign(student)).StatusCode);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("public")]
    [InlineData("weak")]
    [InlineData("malformed")]
    public void InvalidKeysFailWithoutPathOrKeyLeakage(string fault)
    {
        using var fixture = new EmendaSigningFixture();
        switch (fault)
        {
            case "missing": File.Delete(fixture.Path); break;
            case "public": File.WriteAllText(fixture.Path, fixture.Key.ExportSubjectPublicKeyInfoPem()); break;
            case "weak": using (var weak = RSA.Create(1024)) File.WriteAllText(fixture.Path, weak.ExportPkcs8PrivateKeyPem()); break;
            default: File.WriteAllText(fixture.Path, "private-key-canary"); break;
        }
        var error = Assert.Throws<InvalidOperationException>(() => new EmendaStudentAssertionSigner(fixture.Options));
        Assert.DoesNotContain(fixture.Path, error.ToString());
        Assert.DoesNotContain("private-key-canary", error.ToString());
        Assert.Null(error.InnerException);
        Assert.False(fixture.Options.CanUpload);
    }

    [Theory]
    [InlineData("StudentAssertionPrivateKeyPath")]
    [InlineData("StudentAssertionIssuer")]
    [InlineData("StudentAssertionAudience")]
    [InlineData("CallerName")]
    public void PartialAssertionConfigurationFailsDuringRegistration(string missing)
    {
        using var fixture = new EmendaSigningFixture();
        var values = new Dictionary<string, string?>
        {
            ["EmendaService:Enabled"] = "true", ["EmendaService:BaseUrl"] = fixture.Options.BaseUrl,
            ["EmendaService:ApiKey"] = fixture.Options.ApiKey,
            ["EmendaService:StudentAssertionPrivateKeyPath"] = fixture.Path,
            ["EmendaService:StudentAssertionIssuer"] = fixture.Options.StudentAssertionIssuer,
            ["EmendaService:StudentAssertionAudience"] = fixture.Options.StudentAssertionAudience,
            ["EmendaService:CallerName"] = fixture.Options.CallerName
        };
        values.Remove("EmendaService:" + missing);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var error = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddEmendaHttpClient(configuration));
        Assert.Null(error.InnerException);
        Assert.DoesNotContain(fixture.Path, error.ToString());
    }

    [Fact]
    public void ReadOnlyConfigurationDoesNotRequirePrivateKey()
    {
        var options = new EmendaServiceOptions { Enabled = true, BaseUrl = "https://emenda.invalid", ApiKey = "read-key" };
        using var signer = new EmendaStudentAssertionSigner(options);
        Assert.False(options.CanUpload);
        Assert.Equal(503, Assert.Throws<EmendaFailureException>(() => signer.Sign("student-1")).StatusCode);
    }
}

internal sealed class EmendaSigningFixture : IDisposable
{
    public RSA Key { get; } = RSA.Create(2048);
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "emenda-test-" + Guid.NewGuid().ToString("N") + ".pem");
    public EmendaServiceOptions Options { get; }

    public EmendaSigningFixture()
    {
        File.WriteAllText(Path, Key.ExportPkcs8PrivateKeyPem());
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(Path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        Options = new EmendaServiceOptions
        {
            Enabled = true, BaseUrl = "https://emenda.invalid/", ApiKey = "test-service-key",
            StudentAssertionPrivateKeyPath = Path, StudentAssertionIssuer = "portal-test",
            StudentAssertionAudience = "emenda-test", CallerName = "portal-test-caller"
        };
    }

    public void Verify(string assertion, string student, string purpose = "worksheet-images-upload", string route = "/api/intake/extractions/images")
    {
        var segments = assertion.Split('.');
        Assert.Equal(3, segments.Length);
        lock (Key) Assert.True(Key.VerifyData(Encoding.ASCII.GetBytes(segments[0] + "." + segments[1]), Decode(segments[2]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
        using var header = JsonDocument.Parse(Decode(segments[0]));
        Assert.Equal(2, header.RootElement.EnumerateObject().Count());
        Assert.Equal("RS256", header.RootElement.GetProperty("alg").GetString());
        Assert.Equal("emenda-student-assertion+jwt", header.RootElement.GetProperty("typ").GetString());
        using var payload = JsonDocument.Parse(Decode(segments[1]));
        var root = payload.RootElement;
        Assert.Equal(8, root.EnumerateObject().Count());
        Assert.Equal(Options.StudentAssertionIssuer, root.GetProperty("iss").GetString());
        Assert.Equal(Options.StudentAssertionAudience, root.GetProperty("aud").GetString());
        Assert.Equal(Options.CallerName, root.GetProperty("caller").GetString());
        Assert.Equal(student, root.GetProperty("sub").GetString());
        Assert.Equal(purpose, root.GetProperty("purpose").GetString());
        Assert.Equal(route, root.GetProperty("route").GetString());
        var issued = root.GetProperty("iat").GetInt64();
        Assert.Equal(60, root.GetProperty("exp").GetInt64() - issued);
        Assert.InRange(issued, DateTimeOffset.UtcNow.AddSeconds(-10).ToUnixTimeSeconds(), DateTimeOffset.UtcNow.ToUnixTimeSeconds());
    }

    private static byte[] Decode(string value) => Convert.FromBase64String(value.Replace('-', '+').Replace('_', '/') + new string('=', (4 - value.Length % 4) % 4));
    public void Dispose() { Key.Dispose(); File.Delete(Path); }
}
