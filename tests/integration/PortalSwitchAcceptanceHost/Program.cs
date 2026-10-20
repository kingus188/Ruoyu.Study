extern alias student;
extern alias teacher;
extern alias assistant;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using TeacherDb = teacher::TeacherWebApi.Database.TeacherDbContext;
using AssistantDb = assistant::AssistantWebApi.Database.AssistantDbContext;

if (args.Length != 3) throw new ArgumentException("Expected provider JSON, Ruoyu repository root and output JSON.");
var config = JsonDocument.Parse(await File.ReadAllTextAsync(args[0])).RootElement;
var provider = config.GetProperty("address").GetString()!;
var accountId = config.GetProperty("accountId").GetString()!;
var root = Path.GetFullPath(args[1]);
using var upstream = new HttpClient();
var jwks = new JsonWebKeySet(await upstream.GetStringAsync(provider + "/.well-known/jwks"));
var validation = new OpenIdConnectConfiguration { Issuer = config.GetProperty("issuer").GetString()! };
foreach (var key in jwks.GetSigningKeys()) validation.SigningKeys.Add(key);
var students = new AcceptanceStudents(accountId);
var applications = new Dictionary<string, string> { ["student"]="alpha", ["teacher"]="beta", ["assistant"]="gamma" };
foreach (var (key, value) in new Dictionary<string, string> {
    ["CONSUL_HOST"]="127.0.0.1", ["CONSUL_PORT"]="1", ["CONSUL_RETRY_COUNT"]="1", ["CONSUL_TIMEOUT_MS"]="100", ["CONSUL_ENABLE_CACHE"]="false",
    ["PostgreSql__Host"]="localhost", ["PostgreSql__Port"]="5432", ["PostgreSql__Username"]="synthetic", ["PostgreSql__Password"]="synthetic", ["Database__Name"]="acceptance-unused",
    ["IdentityService__Authority"]=provider, ["IdentityService__Issuer"]=validation.Issuer,
    ["IdentityService__Audience"]=config.GetProperty("audience").GetString()!, ["IdentityService__RequireHttpsMetadata"]="false" })
    Environment.SetEnvironmentVariable(key, value);

var teacherDatabase = Guid.NewGuid().ToString();
var assistantDatabase = Guid.NewGuid().ToString();
HttpClient? teacherPeer = null;
using var studentHost = Portal<student::Program>("student", "WebApi", "src/user_portal/backend/WebApi");
using var studentHttp = studentHost.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
using var teacherHost = Portal<teacher::Program>("teacher", "TeacherWebApi", "src/teacher_portal/backend/TeacherWebApi", services => {
    services.RemoveAll<DbContextOptions<TeacherDb>>(); services.RemoveAll<IDbContextOptionsConfiguration<TeacherDb>>();
    services.AddDbContext<TeacherDb>(o => o.UseInMemoryDatabase(teacherDatabase));
});
using var teacherHttp = teacherHost.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
teacherPeer = teacherHttp;
using var assistantHost = Portal<assistant::Program>("assistant", "AssistantWebApi", "src/assistant_portal/backend/AssistantWebApi", services => {
    services.RemoveAll<DbContextOptions<AssistantDb>>(); services.RemoveAll<IDbContextOptionsConfiguration<AssistantDb>>();
    services.AddDbContext<AssistantDb>(o => o.UseInMemoryDatabase(assistantDatabase));
});
using var assistantHttp = assistantHost.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
await SetMembership(true, true);
var builder = WebApplication.CreateBuilder();
builder.WebHost.UseUrls("http://127.0.0.1:0");
var app = builder.Build();
app.MapPost("/__control", async (JsonElement body) => {
    if (body.TryGetProperty("student", out var enabled)) students.Granted = enabled.GetBoolean();
    if (body.TryGetProperty("teacher", out var t) && body.TryGetProperty("assistant", out var a)) await SetMembership(t.GetBoolean(), a.GetBoolean());
    return Results.Ok();
});
app.MapFallback("{**path}", async context => {
    var path = context.Request.Path.Value!;
    var role = path.StartsWith("/teacher/") ? "teacher" : path.StartsWith("/assistant/") ? "assistant" : "student";
    var relative = role == "student" ? path : path[(role.Length + 1)..];
    if (relative.StartsWith("/api/auth/")) {
        using var request = new HttpRequestMessage(new HttpMethod(context.Request.Method), relative + context.Request.QueryString);
        if (context.Request.ContentLength > 0 || context.Request.Headers.ContainsKey("Transfer-Encoding")) request.Content = new StreamContent(context.Request.Body);
        foreach (var header in context.Request.Headers)
            if (!request.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray())) request.Content?.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray());
        using var response = await (role == "teacher" ? teacherHttp : role == "assistant" ? assistantHttp : studentHttp).SendAsync(request);
        context.Response.StatusCode = (int)response.StatusCode;
        context.Response.ContentType = response.Content.Headers.ContentType?.ToString();
        context.Response.Headers.CacheControl = "no-store";
        await response.Content.CopyToAsync(context.Response.Body); return;
    }
    if (relative.StartsWith("/api/")) { await context.Response.WriteAsJsonAsync(new { success = true, data = Array.Empty<object>(), items = Array.Empty<object>(), total = 0 }); return; }
    var folder = Path.Combine(root, "src", (role == "student" ? "user" : role) + "_portal", "frontend", "dist");
    var file = Path.GetFullPath(Path.Combine(folder, relative.TrimStart('/')));
    if (!file.StartsWith(folder + Path.DirectorySeparatorChar) || !File.Exists(file)) file = Path.Combine(folder, "index.html");
    new FileExtensionContentTypeProvider().TryGetContentType(file, out var contentType);
    context.Response.ContentType = contentType ?? "application/octet-stream";
    await context.Response.SendFileAsync(file);
});
await app.StartAsync();
foreach (var role in new[] { "teacher", "assistant" })
{
    using var configured = await upstream.PostAsJsonAsync(provider + "/__control", new {
        application = applications[role], callbackUrl = app.Urls.Single() + "/" + role + "/api/auth/callback"
    });
    configured.EnsureSuccessStatusCode();
}
await File.WriteAllTextAsync(args[2], JsonSerializer.Serialize(new { address = app.Urls.Single(), accountId }));
await app.WaitForShutdownAsync();

WebApplicationFactory<T> Portal<T>(string role, string assemblyName, string directory, Action<IServiceCollection>? database = null) where T : class {
    Environment.SetEnvironmentVariable("ASPNETCORE_TEST_CONTENTROOT_" + assemblyName.ToUpperInvariant(), Path.Combine(root, directory));
    Environment.SetEnvironmentVariable("IdentityService__AppId", "acceptance-" + applications[role]);
    Environment.SetEnvironmentVariable("IdentityService__AppSecret", "synthetic-" + applications[role] + "-secret");
    return new WebApplicationFactory<T>().WithWebHostBuilder(b => {
        b.UseEnvironment("Testing");
        b.ConfigureTestServices(services => {
            database?.Invoke(services);
            if (role == "student") services.AddHttpClient("TeacherPortal")
                .ConfigurePrimaryHttpMessageHandler(() => new TeacherPeerHandler(() => teacherPeer!));
            services.RemoveAll<IStudentInfoFetcher>(); services.AddSingleton<IStudentInfoFetcher>(students);
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, o => {
                o.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(validation);
            });
        });
    });
}
async Task SetMembership(bool teacherGranted, bool assistantGranted) {
    using var ts = teacherHost.Services.CreateScope(); var td = ts.ServiceProvider.GetRequiredService<TeacherDb>();
    td.TeacherAccounts.RemoveRange(td.TeacherAccounts); await td.SaveChangesAsync();
    if (teacherGranted) { td.TeacherAccounts.Add(new teacher::TeacherWebApi.Database.Entity.TeacherAccount { UserId = accountId, Phone = "13900000000" }); await td.SaveChangesAsync(); }
    using var ass = assistantHost.Services.CreateScope(); var ad = ass.ServiceProvider.GetRequiredService<AssistantDb>();
    ad.AssistantAccounts.RemoveRange(ad.AssistantAccounts); await ad.SaveChangesAsync();
    if (assistantGranted) { ad.AssistantAccounts.Add(new assistant::AssistantWebApi.Database.Entity.AssistantAccount { UserId = accountId, Phone = "13900000000", IsActive = true }); await ad.SaveChangesAsync(); }
}
sealed class AcceptanceStudents(string accountId) : IStudentInfoFetcher {
    public bool Granted { get; set; } = true;
    public Task<List<StudentInfo>> FetchAsync(string userId, CancellationToken cancellationToken = default) => Task.FromResult(
        Granted && userId == accountId ? new List<StudentInfo> { new() { Id = "acceptance-student", Name = "Local acceptance student", IsDefault = true } } : new List<StudentInfo>());
}

sealed class TeacherPeerHandler(Func<HttpClient> peer) : HttpMessageHandler {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
        var copy = new HttpRequestMessage(request.Method, request.RequestUri!.PathAndQuery);
        foreach (var header in request.Headers) copy.Headers.TryAddWithoutValidation(header.Key, header.Value);
        return peer().SendAsync(copy, cancellationToken);
    }
}
