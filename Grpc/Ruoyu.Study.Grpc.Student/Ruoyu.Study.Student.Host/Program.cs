using Ruoyu.Study.Student.Infra.Database;
using Ruoyu.Study.Student.Service;

var builder = WebApplication.CreateBuilder(args);

// 添加数据库引擎
builder.Services.AddSingleton<StudentDbEngine>(sp =>
{
    var configuration = sp.GetRequiredService<IConfiguration>();
    return StudentDbEngine.Create(configuration);
});

// 添加 gRPC 服务
builder.Services.AddGrpc();
builder.Services.AddGrpcHealthChecks();

var app = builder.Build();

// 配置 gRPC 端点
app.MapGrpcService<StudentLearningServiceImpl>();
app.MapGrpcHealthChecksService();

app.MapGet("/", () => "Student Learning gRPC Service is running.");

app.Run();
