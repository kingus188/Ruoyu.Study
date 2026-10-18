using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.IdentityModel.Tokens;

namespace Ruoyu.Study.Mistake.Service.Tests;

internal sealed class LegacyProductionHost : IAsyncDisposable
{
    private readonly Process _process;
    private readonly Task<string> _output;
    private readonly Task<string> _errors;
    internal HttpClient Client { get; }
    internal int ProcessId => _process.Id;
    private LegacyProductionHost(Process process, int port)
    {
        _process = process; _output = process.StandardOutput.ReadToEndAsync(); _errors = process.StandardError.ReadToEndAsync();
        Client = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}"), Timeout = TimeSpan.FromSeconds(90) };
    }

    internal static string ConfigureIssuer(SourceIntakeFixture f)
    {
        var issuer = f.Source.Client!.BaseAddress!.ToString().TrimEnd('/');
        var jwk = JsonWebKeyConverter.ConvertFromRSASecurityKey(new RsaSecurityKey(f.UserKey) { KeyId = "user-fixture" });
        f.Source.App!.MapGet("/.well-known/openid-configuration", () => new { issuer, jwks_uri = issuer + "/keys", id_token_signing_alg_values_supported = new[] { "RS256" } });
        f.Source.App!.MapGet("/keys", () => new { keys = new[] { new { kty = "RSA", use = "sig", kid = "user-fixture", alg = "RS256", n = jwk.N, e = jwk.E } } });
        return issuer;
    }

    internal static Dictionary<string, string?> Settings(SourceIntakeFixture f, string endpoint, string bucket, string issuer, bool enabled)
    {
        return new Dictionary<string, string?>
        {
            ["Mistake__ConfigMode"] = "Local", ["ConnectionStrings__MistakeLocal"] = f.Connection,
            ["Mistake__LegacyReturns__Enabled"] = enabled.ToString(), ["Mistake__Student__Enabled"] = "true",
            ["Mistake__SourceIntake__Enabled"] = "false", ["Mistake__SourceTargets__Enabled"] = "false",
            ["Mistake__SourceReturns__Enabled"] = "false", ["Mistake__SourceHandoffs__Enabled"] = "false",
            ["Mistake__Workers__UploadPollingWorker__Enabled"] = "false",
            ["Mistake__Workers__ReanalyzeJobHostedService__Enabled"] = "false",
            ["Mistake__Workers__ReanalyzeJobCleanupService__Enabled"] = "false",
            ["IdentityService__MistakeApiStrictAuth"] = "true", ["IdentityService__MistakeApiResourceAuth"] = "true",
            ["IdentityService__Authority"] = issuer, ["IdentityService__Issuer"] = issuer, ["IdentityService__Audience"] = "intake-users",
            ["IdentityService__RequireHttpsMetadata"] = "true", ["Mistake__Local__Student__Url"] = f.Source.Client!.BaseAddress!.ToString(),
            ["Mistake__Student__ServiceAuthentication__Enabled"] = "true", ["Mistake__Student__ServiceAuthentication__KeyId"] = "fixture",
            ["Mistake__Student__ServiceAuthentication__PrivateKeyPath"] = f.Source.WritePrivateSigningKey(),
            ["SSL_CERT_FILE"] = f.Source.WriteTrustedCa(),
            ["Mistake__Local__Oss__InternalEndpoint"] = endpoint, ["Mistake__Local__Oss__InternalSecure"] = "false",
            ["Mistake__Local__Oss__AccessKey"] = "targetfixture", ["Mistake__Local__Oss__SecretKey"] = "targetfixture2026",
            ["Mistake__Local__Oss__BucketName"] = bucket, ["Mistake__Local__Oss__PublicBaseUrl"] = "http://" + endpoint,
            ["DOTNET_SHUTDOWNTIMEOUTSECONDS"] = "10"
        };
    }

    internal static async Task<LegacyProductionHost> StartAsync(Dictionary<string, string?> settings)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start(); var port = ((IPEndPoint)listener.LocalEndpoint).Port; listener.Stop();
        var configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        var sourceRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var directory = Path.Combine(sourceRoot, "Host", "bin", configuration, "net10.0");
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(Path.Combine(directory, "Ruoyu.Study.Mistake.Host.dll"));
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production"; start.Environment["DOTNET_ENVIRONMENT"] = "Production";
        start.Environment["Mistake__Http__Port"] = port.ToString();
        foreach (var (name, value) in settings) { if (value is null) start.Environment.Remove(name); else start.Environment[name] = value; }
        var host = new LegacyProductionHost(Process.Start(start)!, port);
        try
        {
            await WaitAsync(async () => { try { return (await host.Client.GetAsync("/health/live")).IsSuccessStatusCode; } catch (HttpRequestException) { return false; } }, TimeSpan.FromSeconds(25));
            return host;
        }
        catch { await host.DisposeAsync(); throw; }
    }

    internal static async Task WaitAsync(Func<Task<bool>> predicate, TimeSpan limit)
    {
        using var timeout = new CancellationTokenSource(limit);
        while (!await predicate()) await Task.Delay(100, timeout.Token);
    }

    internal async Task CrashAsync()
    {
        if (!_process.HasExited) _process.Kill(entireProcessTree: true);
        await _process.WaitForExitAsync();
    }
    public async ValueTask DisposeAsync()
    {
        await CrashAsync(); Client.Dispose();
        var output = await _output + await _errors;
        var directory = Environment.GetEnvironmentVariable("LEGACY_RETURN_PROCESS_EVIDENCE");
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
            await File.WriteAllTextAsync(Path.Combine(directory, "host-" + _process.Id + ".log"), output);
        }
        _process.Dispose();
    }
}
