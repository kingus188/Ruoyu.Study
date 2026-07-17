# Consul 共享接入能力

## 目标

`ruoyu.common` 下新增独立共享项目，统一承载 Ruoyu.Study 各服务接入 Consul 所需的公共能力，避免每个服务重复维护一份 KV Loader、缓存和 Discovery 注册逻辑。

## 放置位置

- 共享项目路径：`src/ruoyu.common/backend/Ruoyu.Study.Consul.Shared/`
- 目标消费方：各服务的 `Host` 项目
- 非消费方：`Identity` 当前不引用该项目，继续保留本地实现，避免后续拆仓时反向依赖 `ruoyu.common`

## 能力边界

共享项目负责：

- 读取 `Consul:` 配置节和 `CONSUL_*` 环境变量
- 调用 Consul HTTP KV API 拉取 `config/ruoyu/*`
- 忽略 JSON 中的 `__comment` 保留字段
- 把 KV 快照按 `appsettings < Consul < env/cmd` 优先级合并回 `IConfiguration`
- 本地缓存读写与回退
- 启动期诊断摘要与敏感值脱敏
- Steeltoe Consul Discovery 注册

共享项目不负责：

- 各服务自己的默认 `ServiceName`
- 各服务的 `/consul/status`、`/consul/cache/invalidate` 等运维端点
- 各服务的数据库名、端口、健康检查路径
- 各服务特有的启动日志摘要

> 注：Serilog + Loki 日志接入扩展也放在本项目中（`AddRuoyuLokiSink` / `UseRuoyuSerilog`），详见 [logging-shared.md](./logging-shared.md)。Loki:Uri 通过 Consul KV 共享，与本项目天然耦合。

## 共享 API 形态

建议对外暴露以下公共类型和扩展方法：

- `RuoyuConsulOptions`
- `RuoyuConsulKvLoader`
- `RuoyuConsulCacheService`
- `RuoyuConsulRuntimeState`
- `StartupDiagnosticsFormatter`
- `IConfigurationBuilder.AddRuoyuConsulConfiguration(IConfiguration config)`
- `IServiceCollection.AddRuoyuConsulDiscovery(IConfiguration config)`

## 配置约定

共享项目遵循仓库级 Consul 约定：

- 只读取单层共享前缀 `config/ruoyu/*`
- 只承载跨项目共享配置
- 项目私有配置必须保留在各自 `appsettings.json`、启动脚本或代码默认值中

当前计划先支持以下共享主题：

- `config/ruoyu/shared.json`
  - `PostgreSql:Host`
  - `PostgreSql:Port`
  - `PostgreSql:Username`
  - `PostgreSql:Password`
  - `Oss:Endpoint`
  - `Oss:AccessKey`
  - `Oss:SecretKey`
  - `Oss:BucketName`
  - `Oss:PublicEndpoint`
  - `OpenSearch:Url`
  - `Loki:Uri`
- `config/ruoyu/service-endpoints.json`
  - `IdentityService:*`
  - `StudentService:Url`
- `config/ruoyu/serilog.json`
  - `Serilog:MinimumLevel:*`

## 首批接入服务

首批迁移到该共享项目的服务：

- `src/services/ruoyu.doclibrary`
- `src/services/ruoyu.homework`
- `src/services/ruoyu.mistake`

这些服务改造后，`start.sh` 只保留：

- `CONSUL_HTTP_ADDR`
- `CONSUL_TOKEN`
- 服务端口
- 服务私有参数，如数据库名、索引名、API Key

## 后续演进

- `Identity` 继续保留当前本地实现，后续如需完全脱离仓库，可直接带走，不依赖 `ruoyu.common`
- 其余服务后续按同一共享项目逐步接入，不再复制粘贴 `Identity` 当前的私有 Consul 代码
