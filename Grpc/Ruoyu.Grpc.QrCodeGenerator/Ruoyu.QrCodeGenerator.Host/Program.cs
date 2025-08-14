using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Qz.Infra.Database.SQLite;
using Qz.Infra.GrpcBase.Core;
using Ruoyu.QrCodeGenerator.Service;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

var sqlConfig = config.GetSection("ConnectionStrings").GetValue<string>("Value");
var executor = new SQLiteExecutor(sqlConfig, "QrGenerator.db");

// 一行注册所有服务（自动包含状态服务）
builder.Services.AddGrpcServices(config, executor,
    serviceName: "QrGenerator.Grpc",
    grpcServices:
    [
        typeof(QrServiceImpl)
    ],
    version: "1.0.0"
);

var app = builder.Build();

// 一行映射所有端点
app.UseGrpcEndpoints();

app.Run();