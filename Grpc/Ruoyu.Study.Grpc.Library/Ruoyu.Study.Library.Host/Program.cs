using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Qz.Infra.Database;
using Qz.Infra.Database.SQLite;
using Qz.Infra.GrpcBase.Core;
using Ruoyu.Study.Library.Infra.Database;
using Ruoyu.Study.Library.Service;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

var sqlConfig = config.GetSection("ConnectionStrings").GetValue<string>("Value");
var executor = new SQLiteExecutor(sqlConfig, "Library.db");
DbContainer.Add(new LibraryDbEngine(executor));

// 注册题目数据库创建事件
QuestionLibraryDb.CreateExecutor += (subject, grade) => new SQLiteExecutor(sqlConfig, $"Question-{subject}-{grade}.db");

// 一行注册所有服务（自动包含状态服务）
builder.Services.AddGrpcServices(config, executor,
    serviceName: "Library.Grpc",
    grpcServices:
    [
        typeof(LibraryServiceImpl)
    ],
    version: "1.0.0"
);

var app = builder.Build();

// 一行映射所有端点
app.UseGrpcEndpoints();

app.Run();
