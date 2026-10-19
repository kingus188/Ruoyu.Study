using Ruoyu.Study.PortalAuthBff.Shared;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Ruoyu.Study.PortalAuthBff.Shared.Controllers;
using Ruoyu.Study.PortalAuthBff.Shared.Services;

var builder = WebApplication.CreateBuilder(args);

// Default configuration (overridable per-test via WithWebHostBuilder or factory overrides)
builder.Configuration["Sso:AllowedOrigins:0"] = "http://localhost:5000";
builder.Configuration["IdentityService:Authority"] = "http://identity-test";
builder.Configuration["IdentityService:AppId"] = "test-app-id";
builder.Configuration["IdentityService:AppSecret"] = "test-app-secret";

// Register controllers from the shared library + test controllers (TestPortalSsoController)
builder.Services.AddControllers()
    .AddApplicationPart(typeof(EnumOptionsController).Assembly);

// HttpClient for Identity service — handler is overridden by CustomWebApplicationFactory
builder.Services.AddHttpClient("IdentitySmsActions");

// Shared services (concrete implementations from PortalAuthBff.Shared)
builder.Services.AddSingleton<IIdentitySmsService, IdentitySmsService>();
builder.Services.AddSingleton<IIdentityTokenExchange, IdentityTokenExchange>();
builder.Services.AddIdentityPasswordChange();
builder.Services.AddIdentityLoginOptions();
builder.Services.AddSingleton<IStudentInfoFetcher, StudentInfoFetcher>();

var app = builder.Build();
app.UsePasswordChangeNoStore();
app.UseLoginOptionsNoStore();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();

public partial class Program { }
