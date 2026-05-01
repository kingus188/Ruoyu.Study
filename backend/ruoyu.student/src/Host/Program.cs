using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(5005, listenOptions =>
    {
        listenOptions.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http2;
    });
});

builder.Services.AddDbContext<StudentDbContext>(options =>
{
    var connectionString = builder.Configuration.GetConnectionString("StudentDb");
    options.UseNpgsql(connectionString);
});

builder.Services.AddScoped<IStudentProfileRepository, StudentProfileRepository>();
builder.Services.AddScoped<ICheckInRepository, CheckInRepository>();
builder.Services.AddScoped<IStudentUserMappingRepository, StudentUserMappingRepository>();
builder.Services.AddScoped<IStudentOpenSubjectRepository, StudentOpenSubjectRepository>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

builder.Services.AddScoped<CheckInDomainService>();
builder.Services.AddScoped<StudentProfileDomainService>();
builder.Services.AddScoped<StudentUserMappingDomainService>();
builder.Services.AddScoped<StudentOpenSubjectDomainService>();

builder.Services.AddGrpc();
builder.Services.AddGrpcHealthChecks();

builder.Services.AddHealthChecks()
    .AddDbContextCheck<StudentDbContext>("studentdb");

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    await DatabaseInitializer.InitializeAsync(dbContext, logger);
}

app.MapGrpcService<StudentLearningServiceImpl>();
app.MapGrpcService<StudentManagementGrpcServiceImpl>();
app.MapGrpcHealthChecksService();

app.MapGet("/", () => "Student Learning gRPC Service is running.");

app.Run();
