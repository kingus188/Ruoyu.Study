using Microsoft.AspNetCore.Http;

var builder = WebApplication.CreateBuilder(args);

// ========== Service Registrations ==========
// 骨架阶段：仅注册基础服务，待后续模块实现时补充：
// - JWT Bearer (OIDC Authority)
// - DbContext (PostgreSQL ruoyu_assistant)
// - gRPC Clients (Mistake / Student)
// - HttpClient (IdentityService / DocLibrary / QuestionBank / TeacherPortal)
// - Serilog + Loki

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:5176"];
        policy.WithOrigins(origins)
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "Assistant Portal API", Version = "v1" });
});

var app = builder.Build();

app.Logger.LogInformation("Assistant Portal starting");
app.Logger.LogInformation("Listening: {Urls}", Environment.GetEnvironmentVariable("ASPNETCORE_URLS") ?? "(default)");

app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "Assistant Portal API v1"));
}

// 骨架阶段：暂无鉴权中间件，所有端点匿名可访问
// 后续实现时加入：app.UseAuthentication(); app.UseAuthorization();

app.MapControllers();

app.MapGet("/", () => "Assistant Portal WebApi is running.").AllowAnonymous();
app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTimeOffset.UtcNow })).AllowAnonymous();

app.Run();

// Make Program class public for integration tests (WebApplicationFactory<Program>)
public partial class Program;
