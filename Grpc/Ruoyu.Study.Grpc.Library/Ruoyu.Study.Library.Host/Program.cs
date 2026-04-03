using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Ruoyu.Study.Library.Domain;
using Ruoyu.Study.Library.Database;
using Ruoyu.Study.Library.Service;
using Ruoyu.Study.Library.Service.Mapping;
using Ruoyu.Study.Library.Service.Validation;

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

// 注入 IMemoryCache 到 KnowledgeService
builder.Services.AddScoped<KnowledgeService>(sp =>
{
    var dbContext = sp.GetRequiredService<LibraryDbContext>();
    var cache = sp.GetRequiredService<Microsoft.Extensions.Caching.Memory.IMemoryCache>();
    return new KnowledgeService(dbContext, cache);
});

// 注册 gRPC 服务
builder.Services.AddGrpc(options =>
{
    options.Interceptors.Add<ValidationInterceptor>();
});
builder.Services.AddGrpcReflection();

// 注册 FluentValidation 验证器
builder.Services.AddValidatorsFromAssemblyContaining<AddOrUpdateQuestionRequestValidator>();
builder.Services.AddSingleton<ValidationInterceptor>();

// 注册内存缓存
builder.Services.AddMemoryCache(options =>
{
    options.SizeLimit = 1024; // 缓存条目数量限制
});

// 添加 Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "Library gRPC API", Version = "v1" });
});

var app = builder.Build();

// 自动迁移数据库
using (var scope = app.Services.CreateScope())
{
    var libraryDb = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
    libraryDb.Database.Migrate();
}

// 配置 Swagger
app.UseSwagger();
app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "Library gRPC API v1"));

// 启用 gRPC-Web (必须在 UseRouting 之后)
app.UseGrpcWeb();

// 映射 gRPC 端点
app.MapGrpcService<LibraryServiceImpl>();
app.MapGrpcReflectionService();

// 健康检查端点
app.MapGet("/health", () => "Healthy");

app.Run();