using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using WebApi.Services;

namespace WebApi.Tests;

internal sealed class AiTutorFactory : WebApplicationFactory<Program>
{
    private const string Issuer = "http://localhost:5002";
    private const string Audience = "QuantumZhou.microservices";
    private static readonly SymmetricSecurityKey Key = new(Encoding.UTF8.GetBytes("ai-tutor-synthetic-signing-key-at-least-32"));
    private readonly Dictionary<string, string?> previous = new();
    internal AiTutorHandler Handler { get; } = new();
    internal AiTutorLogs Logs { get; } = new();
    internal string? Url { get; set; } = "https://provider.example.test/prefix/";
    internal TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(110);
    internal TimeSpan ChatFirst { get; set; } = TimeSpan.FromSeconds(110);
    internal TimeSpan ChatIdle { get; set; } = TimeSpan.FromSeconds(30);
    internal TimeSpan ChatTotal { get; set; } = TimeSpan.FromSeconds(165);
    internal bool RealTransport { get; set; }

    internal AiTutorFactory()
    {
        foreach (var pair in new Dictionary<string, string?>
        {
            ["CONSUL_HOST"] = "127.0.0.1", ["CONSUL_PORT"] = "1", ["CONSUL_TIMEOUT_MS"] = "20",
            ["CONSUL_RETRY_COUNT"] = "0", ["CONSUL_ENABLE_CACHE"] = "false",
            ["IdentityService__AppId"] = "ai-app-canary", ["IdentityService__AppSecret"] = "ai-secret-canary",
            ["IdentityService__Authority"] = Issuer, ["IdentityService__Issuer"] = Issuer,
            ["IdentityService__Audience"] = Audience, ["IdentityService__RequireHttpsMetadata"] = "false"
        })
        {
            previous[pair.Key] = Environment.GetEnvironmentVariable(pair.Key);
            Environment.SetEnvironmentVariable(pair.Key, pair.Value);
        }
    }

    internal static string Token(string? invalid = null) => new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
        invalid == "issuer" ? "https://wrong.invalid" : Issuer, invalid == "audience" ? "wrong-app" : Audience,
        [new Claim("sub", "account-canary")], DateTime.UtcNow.AddMinutes(-10), DateTime.UtcNow.AddMinutes(invalid == "expired" ? -5 : 5),
        new SigningCredentials(invalid == "signature" ? new SymmetricSecurityKey(Encoding.UTF8.GetBytes("wrong-ai-tutor-signature-at-least-32")) : Key, SecurityAlgorithms.HmacSha256)));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<Serilog.Core.ILogEventSink>(Logs);
            services.RemoveAll<AiTutorOptions>();
            services.AddSingleton(new AiTutorOptions(Url) { OperationTimeout = Timeout, ChatFirstOutputTimeout = ChatFirst, ChatInactivityTimeout = ChatIdle, ChatTotalTimeout = ChatTotal });
            if (!RealTransport) services.AddHttpClient("AiTutor").ConfigurePrimaryHttpMessageHandler(() => Handler);
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                var config = new OpenIdConnectConfiguration { Issuer = Issuer }; config.SigningKeys.Add(Key);
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(config);
            });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        foreach (var pair in previous) Environment.SetEnvironmentVariable(pair.Key, pair.Value);
    }

    internal sealed class AiTutorLogs : Serilog.Core.ILogEventSink
    {
        internal ConcurrentQueue<string> Messages { get; } = new();
        public void Emit(Serilog.Events.LogEvent item) => Messages.Enqueue(item.RenderMessage() + item.Exception);
    }

    internal sealed class AiTutorHandler : HttpMessageHandler
    {
        internal ConcurrentQueue<(Uri Uri, string Body, Dictionary<string, string> Headers, HttpRequestMessage Original)> Calls { get; } = new();
        internal Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? Respond { get; set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls.Enqueue((request.RequestUri!, await request.Content!.ReadAsStringAsync(ct),
                request.Headers.ToDictionary(x => x.Key, x => string.Join(",", x.Value)), request));
            return Respond is null ? Response("{\"subject\":\"\",\"question\":\"recognized\",\"answer\":\"x=2\",\"steps\":\"Subtract 1 from both sides: x=2.\",\"points\":\"Linear equations\"}") : await Respond(request, ct);
        }
    }

    internal static HttpResponseMessage Response(string body, int status = 200, string media = "application/json")
        => new((HttpStatusCode)status) { Content = new StringContent(body, Encoding.UTF8, media) };
}
