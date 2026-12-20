using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.Common.Constants;
using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace Ruoyu.Study.PortalAuthBff.Shared.OpenAgent;

public sealed record AgentSelection(string ScopeId, Dictionary<string, string> Context);
public sealed record PortalAgentToken(string Value, DateTimeOffset Expires);

public sealed class AgentGateway(IConfiguration config, IHttpClientFactory clients) : IDisposable
{
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = 2048 });
    private string Setting(string key) => config["OpenAgent:" + key] ?? "";
    private string ClientId => config["IdentityService:AppId"] ?? "";
    private string Secret => config["IdentityService:AppSecret"] ?? "";
    private string Authority => config["IdentityService:Authority"]?.TrimEnd('/') ?? "";
    public string Agent => Setting("AgentId");
    public string Role => Setting("Role");
    private string Audience => Setting("Audience");
    private string Router => Setting("Router").TrimEnd('/');
    public bool Enabled => config.GetValue<bool>("OpenAgent:Enabled")
        && Setting("ScopeSecret").Length >= 32 && Secure(Authority) && Secure(Router)
        && new[] { ClientId, Secret, Agent, Audience, Role, Setting("Tenant") }.All(s => !string.IsNullOrWhiteSpace(s))
        && (config.GetValue<bool>("OpenAgent:MeshClientCertificate") || Setting("CertificatePath").Length > 0);

    private static bool Secure(string value) => Uri.TryCreate(value, UriKind.Absolute, out var url)
        && url.Scheme == "https" && url.UserInfo + url.Query + url.Fragment == "";

    public bool Allowed(string user)
    {
        string[] accounts = config.GetSection("OpenAgent:Accounts").Get<string[]>() ?? [];
        return Enabled && (accounts.Contains("*") || accounts.Contains(user, StringComparer.OrdinalIgnoreCase));
    }

    public bool TrustedCallback(IPAddress? remote) => Enabled && remote != null
        && (config.GetSection("OpenAgent:CallbackPeers").Get<string[]>() ?? [])
            .Contains((remote.IsIPv4MappedToIPv6 ? remote.MapToIPv4() : remote).ToString());

    public AgentSelection Select(StudentInfo student, int? subject)
    {
        var fields = new Dictionary<string, string>();
        if (GradeConstants.IsValid(student.Grade)) fields["grade"] = GradeConstants.GetFullDisplayName(student.Grade);
        if (subject.HasValue) fields["subject"] = SubjectConstants.DisplayNames[subject.Value];
        var tuple = JsonSerializer.SerializeToUtf8Bytes(new object?[]
            { ClientId, Setting("Tenant"), Agent, student.Id.ToLowerInvariant(), subject });
        return new("sc_" + Convert.ToHexStringLower(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(Setting("ScopeSecret")), tuple)), fields);
    }

    private string CacheKey(string subject, string source) => Convert.ToHexString(SHA256.HashData(
        JsonSerializer.SerializeToUtf8Bytes(new[] { Authority, ClientId, Audience, Setting("Tenant"), Role, subject, source })));

    public void Forget(string subject, string source) => cache.Remove(CacheKey(subject, source));

    public async Task<PortalAgentToken?> ExchangeAsync(string subject, string source, CancellationToken ct)
    {
        if (!Allowed(subject) || string.IsNullOrEmpty(source)) return null;
        string key = CacheKey(subject, source);
        if (cache.TryGetValue(key, out PortalAgentToken? existing)) return existing;
        using var client = clients.CreateClient("AgentToken");
        using var request = new HttpRequestMessage(HttpMethod.Post, Authority + "/oauth2/token");
        string credentials = WebUtility.UrlEncode(ClientId) + ":" + WebUtility.UrlEncode(Secret);
        request.Headers.Authorization = new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials)));
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "urn:ietf:params:oauth:grant-type:token-exchange",
            ["subject_token_type"] = "urn:ietf:params:oauth:token-type:access_token",
            ["subject_token"] = source, ["audience"] = Audience
        });
        var start = DateTimeOffset.UtcNow;
        using var response = await client.SendAsync(request, ct);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
            return null;
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        int seconds = body.GetProperty("expires_in").GetInt32();
        string? value = body.GetProperty("access_token").GetString();
        if (seconds is < 1 or > 300 || string.IsNullOrEmpty(value) || body.TryGetProperty("refresh_token", out _)
            || body.GetProperty("token_type").GetString() != "Bearer"
            || body.GetProperty("issued_token_type").GetString() != "urn:ietf:params:oauth:token-type:access_token")
            return null;
        var issued = new PortalAgentToken(value, start.AddSeconds(seconds));
        if (seconds > 20) cache.Set(key, issued, new MemoryCacheEntryOptions
            { AbsoluteExpiration = start.AddSeconds(Math.Min(60, seconds - 15)), Size = 1 });
        return issued;
    }

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, AgentSelection selection,
        PortalAgentToken token, HttpContent? body, CancellationToken ct)
    {
        using var client = clients.CreateClient("AgentRouter");
        using var request = new HttpRequestMessage(method, Router + "/api/v1/agent/" + path) { Content = body };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Value);
        request.Headers.Add("X-Agent-Id", Agent);
        request.Headers.Add("X-OpenAgent-Scope-Id", selection.ScopeId);
        request.Headers.Add("X-OpenAgent-Contract", "1");
        return await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
    }

    public void Dispose() => cache.Dispose();
}

public static class AgentGatewayRegistration
{
    public static IApplicationBuilder UseAgentContext(this IApplicationBuilder app)
        => app.Use((HttpContext ctx, RequestDelegate next) =>
            ctx.GetEndpoint()?.Metadata.GetMetadata<AgentProviderAttribute>() == null ? next(ctx)
                : ctx.RequestServices.GetRequiredService<AgentContextStore>().RestoreAsync(ctx, next));

    public static IServiceCollection AddPortalAgent(this IServiceCollection services)
    {
        services.AddSingleton<AgentGateway>();
        services.AddSingleton<AgentContextStore>();
        services.AddHttpClient("AgentToken", client => client.Timeout = TimeSpan.FromSeconds(12))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        services.AddHttpClient("AgentRouter", client => client.Timeout = TimeSpan.FromSeconds(60))
            .ConfigurePrimaryHttpMessageHandler(sp =>
            {
                var config = sp.GetRequiredService<IConfiguration>();
                var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false };
                if (config["OpenAgent:CertificatePath"] is { Length: > 0 } file)
                    handler.ClientCertificates.Add(X509CertificateLoader.LoadPkcs12FromFile(
                        file, config["OpenAgent:CertificatePassword"], X509KeyStorageFlags.EphemeralKeySet));
                return handler;
            });
        return services;
    }
}
