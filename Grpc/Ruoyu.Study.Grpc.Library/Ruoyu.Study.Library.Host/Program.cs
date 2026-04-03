using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Ruoyu.Study.Library.Domain;
using Ruoyu.Study.Library.Infra.Database;
using Ruoyu.Study.Library.Service;
using Ruoyu.Study.Library.Service.Mapping;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// 注册 Mapster 映射配置
MappingConfig.RegisterMappings();

// 获取数据库连接字符串
var libraryConnectionString = config.GetConnectionString("LibraryDb") ?? "Data Source=Library.db";
var questionDbPath = config.GetConnectionString("QuestionDbPath") ?? "Data Source=Question-{subject}-{grade}.db";

// 注册 EF Core DbContext
builder.Services.AddDbContext<LibraryDbContext>(options =>
    options.UseSqlite(libraryConnectionString));

// 注册题目数据库工厂
builder.Services.AddSingleton<IQuestionDbContextFactory>(provider =>
    new QuestionDbContextFactory(questionDbPath));

// 注册领域服务
builder.Services.AddScoped<IKnowledgeService, KnowledgeService>();
builder.Services.AddScoped<IQuestionService, QuestionService>();
builder.Services.AddScoped<IQuestionKnowledgeService, QuestionKnowledgeService>();

// 注册 gRPC 服务
builder.Services.AddGrpc();
builder.Services.AddGrpcReflection();

var app = builder.Build();

// 自动迁移数据库
using (var scope = app.Services.CreateScope())
{
    var libraryDb = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
    libraryDb.Database.Migrate();
}

// 映射 gRPC 端点
app.MapGrpcService<LibraryServiceImpl>();
app.MapGrpcReflectionService();

// 健康检查端点
app.MapGet("/health", () => "Healthy");

app.Run();
