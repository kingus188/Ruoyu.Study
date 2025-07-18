using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Qz.Infra.Database;
using Qz.Infra.Database.SQLite;
using Qz.Infra.GrpcBase.Core;
using Ruoyu.Study.Vocabulary.Infra.Database;
using Ruoyu.Study.Vocabulary.Service;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

var sqlConfig = config.GetSection("ConnectionStrings").GetValue<string>("Value");
var executor = new SQLiteExecutor(sqlConfig, "Vocabulary.db");
DbContainer.Add(new VocabularyDbEngine(executor));

// 一行注册所有服务（自动包含状态服务）
builder.Services.AddGrpcServices(config, executor,
    serviceName: "Vocabulary.Grpc",
    grpcServices:
    [
        typeof(VocabularyServiceImpl),
        typeof(VocabularyBookServiceImpl),
        typeof(VocabularyBookEntryGrpcServiceImpl),
    ],
    version: "1.0.0"
);

var app = builder.Build();

// 一行映射所有端点
app.UseGrpcEndpoints();

app.Run();