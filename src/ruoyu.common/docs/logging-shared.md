# Serilog + Loki 共享日志接入

## 目标

`ruoyu.common` 在 `Ruoyu.Study.Consul.Shared` 项目中统一承载 Serilog + Grafana Loki 日志接入的公共扩展，避免每个服务重复维护 `SerilogHostBuilderExtensions.cs` 和 Loki URI 注入代码。

## 放置位置

- 共享项目路径：`src/ruoyu.common/backend/Ruoyu.Study.Consul.Shared/`
- 共享代码文件：`Serilog/RuoyuSerilogExtensions.cs`
- 命名空间：`Ruoyu.Study.Consul.Shared`
- 非消费方：`Identity` 不引用该项目，继续保留本地 `SerilogHostBuilderExtensions.cs` 实现，避免拆仓时反向依赖 `ruoyu.common`

## 能力边界

共享项目负责：

- 读取 `Loki:Uri` 配置（优先来自 Consul KV `config/ruoyu/shared.json`），注入到 `Serilog:WriteTo:1:Args:uri` 覆盖 appsettings 兜底值
- 配置 Serilog Logger：Console + GrafanaLoki 双 Sink
- 统一 Enricher：`FromLogContext` / `WithMachineName` / `WithThreadId` / `ServiceName` / `ServiceVersion` / `InstanceId`
- 从 `IConfiguration` 和 `IServiceProvider` 读取 Serilog 配置与注入 Logger

共享项目不负责：

- 各服务的 `ServiceName`（由调用方传入）
- appsettings.json 中的 `Serilog` 配置节内容（各服务维护，仅 `labels[0].value` 不同）
- 各服务的启动诊断日志（由各服务自行输出）

## 共享 API

对外暴露以下扩展方法（`Ruoyu.Study.Consul.Shared` 命名空间）：

### `AddRuoyuLokiSink`

```csharp
public static ConfigurationManager AddRuoyuLokiSink(this ConfigurationManager configuration)
```

- 读取 `Loki:Uri`，若非空则通过 `AddInMemoryCollection` 覆盖 `Serilog:WriteTo:1:Args:uri`
- 必须在 `UseRuoyuSerilog` 之前调用
- Loki Sink 在 uri 为 null 时会抛 `ArgumentNullException`，appsettings.json 中提供 fallback uri 确保服务能启动

### `UseRuoyuSerilog`

```csharp
public static IHostBuilder UseRuoyuSerilog(
    this IHostBuilder hostBuilder,
    string serviceName,
    string serviceVersion = "1.0.0")
```

- 配置 Serilog：6 个 Enricher + `ReadFrom.Configuration` + `ReadFrom.Services`
- `serviceName` 作为 Loki label `service` 的值，用于 Grafana 日志筛选

## 调用方式

各服务 Program.cs 中的标准接入模式（两行）：

```csharp
using Ruoyu.Study.Consul.Shared;

builder.Configuration.AddRuoyuConsulConfiguration(builder.Configuration);
builder.Configuration.AddRuoyuLokiSink();
builder.Host.UseRuoyuSerilog("Ruoyu.Study.<ServiceName>");
```

## 配置约定

### Consul KV（`config/ruoyu/shared.json`）

- `Loki:Uri` — Loki 服务地址（容器内 `http://ruoyu-loki:3100`）

### appsettings.json

每个服务必须包含以下配置节：

```json
{
  "Serilog": {
    "Using": ["Serilog.Sinks.Console", "Serilog.Sinks.Grafana.Loki"],
    "MinimumLevel": {
      "Default": "Information",
      "Override": {
        "Microsoft.AspNetCore": "Warning",
        "Microsoft.EntityFrameworkCore.Database.Command": "Warning"
      }
    },
    "WriteTo": [
      { "Name": "Console" },
      {
        "Name": "GrafanaLoki",
        "Args": {
          "uri": "http://ruoyu-loki:3100",
          "labels": [{ "key": "service", "value": "Ruoyu.Study.<ServiceName>" }]
        }
      }
    ]
  },
  "Loki": {
    "Uri": "http://localhost:3100"
  },
  "Consul": {
    "Host": "host.docker.internal",
    "Port": 8500,
    "ServiceName": "Ruoyu.Study.<ServiceName>",
    "KvPrefix": "config/ruoyu",
    "TimeoutMs": 3000,
    "RetryCount": 3,
    "EnableCache": true,
    "CacheDirectory": "./data/consul"
  }
}
```

- `Serilog:WriteTo:1:Args:uri` — appsettings 兜底值，由 `AddRuoyuLokiSink` 用 Consul 的 `Loki:Uri` 覆盖
- `Loki:Uri` — 本地开发兜底值（`localhost:3100`），生产环境由 Consul KV 覆盖为 `ruoyu-loki:3100`
- `Consul` — Consul 客户端配置

## NuGet 包依赖

`Ruoyu.Study.Consul.Shared.csproj` 引用以下 Serilog 包（各服务 Host 不再单独引用）：

- `Serilog.AspNetCore` 8.0.0
- `Serilog.Enrichers.Environment` 3.0.0
- `Serilog.Enrichers.Thread` 4.0.0
- `Serilog.Settings.Configuration` 8.0.0
- `Serilog.Sinks.Console` 6.0.0
- `Serilog.Sinks.Grafana.Loki` 8.3.2

## 接入清单

| 服务 | 原状态 | 改造内容 |
|------|--------|---------|
| mistake | 本地扩展 + Serilog 包 | 删除本地扩展，移除 Serilog 包，改用 common 方法 |
| doclibrary（已迁出为 Doctheca，ADR-0012） | 本地扩展 + Serilog 包 | 同上 |
| student | 已接入 Consul | 新增 Loki 代码 + appsettings 配置节 |
| homework | 已接入 Consul | 同上 |
| questionBank（已迁出为 Quaestura，ADR-0011） | 未接入 Consul | 接入 Consul + Loki + appsettings 配置节 |
| TeacherWebApi | 未接入 Consul | 同上 |
| UserPortal WebApi | 未接入 Consul | 同上 |
| AssistantWebApi | 未接入 Consul | 同上 |
| Admin.WebApi | 未接入 Consul | 同上 |
| Identity | 本地扩展 | **不改**（保持独立性） |

## 后续演进

- 新增服务接入 Loki 时，只需引用 `Ruoyu.Study.Consul.Shared`，添加两行代码 + appsettings 配置节
- Serilog Enricher 策略变更只需改 common 一处
