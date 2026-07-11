# Consul 集成方案：服务发现 + 配置中心

> 模式：ADR + 实现规格 + 配置清单 三合一文档

## 状态

- **决策状态**：已接受（Accepted）— 2026-07-11
- **实施状态**：未开始
- **负责人**：待分配

## 1. 背景与问题

### 1.1 当前部署痛点

| 痛点 | 具体表现 | 影响 |
|------|---------|------|
| **硬编码服务地址** | `start-api.sh` 中写死 `ruoyu-identity:5002`、`ruoyu-student:5005` 等容器名 | 扩缩容 / 迁移需手动改脚本；地址写错排查成本高 |
| **环境变量膨胀** | Identity 服务曾需注入大量环境变量（RSA_MASTER_KEY、数据库地址/密码、App ID/Secret） | 脚本增长、参数传递链路过长、增删参数需改多个脚本 |
| **无服务发现** | 无 Consul / Nacos / etcd 等注册中心，服务间通信依赖 Docker DNS | 容器名变动即故障；缺少健康检查驱动的流量摘除 |
| **配置散落** | 非密钥配置散落在各服务 `appsettings.json`，密钥散落在各 `start-api.sh` | 配置变更需逐服务排查；无法统一审计 |
| **无运行时动态刷新** | 配置变更需重启服务 | 生产环境变更窗口受限 |

### 1.2 预期收益

| 收益 | 说明 |
|------|------|
| **集中配置** | 所有非密钥配置统一存放到 Consul KV，脚本只需注入 1 个 Consul 地址 |
| **服务发现** | 服务地址从硬编码 → 运行时查询，扩缩容自动感知 |
| **健康检查** | Consul Health Check 自动摘除不健康实例 |
| **运行时刷新** | 配置变更无需重启服务（通过 `IOptionsMonitor<T>`） |
| **审计与回滚** | Consul KV API 天然支持历史版本；配合备份可回滚 |

## 2. 方案选型

### 2.1 候选方案对比

| 维度 | **Consul（选择）** | Nacos | Apollo | 自建 Config Server |
|------|-------------------|-------|--------|-------------------|
| **一致性模型** | CP（Raft） | AP（Distro）/ CP 可选 | CP（DB） | 自定 |
| **服务发现** | ✅ 内置 | ✅ 内置 | ❌（需配合 Nacos CMDB） | ❌（需自建） |
| **KV 配置** | ✅ 内置 | ✅ 内置 | ✅ 内置（强项） | ✅ 自建 |
| **健康检查** | ✅ 多种（HTTP/TCP/Script/TTL）| ✅ 心跳 | ✅ 依靠部署 | ❌（需自建） |
| **.NET 支持** | Steeltoe 官方支持（成熟） | nacos-sdk-csharp（社区） | apollo.net（社区） | 自写 |
| **运维复杂度** | 单节点 ≈ 0.1 人天/月 | 单节点 ≈ 0.1 人天/月 | 需 MySQL 依赖 | 需自维护 |
| **中文生态** | 好 | 最好（阿里系） | 好（携程系） | 无 |
| **许可证** | BSL → MPL 2.0 | Apache 2.0 | Apache 2.0 | - |

### 2.2 选择理由

1. **服务发现 + 配置中心 + KV 三位一体**，一个组件解决当前所有痛点，避免引入多个系统
2. **CP 一致性**保证配置和服务注册数据准确，符合配置中心的语义要求
3. **Steeltoe 官方支持**：`.NET 8` 的 `Steeltoe.Configuration.Consul` + `Steeltoe.Discovery.Consul` 是成熟集成路径，无需自写客户端
4. **运维极简**：单节点镜像 <150MB，一个容器即可起步，后续可平滑升级到 3 节点 Raft 集群
5. **环境脚本定位匹配**：Consul 与现有 `script/env-script/` 中的 Postgres/SeaweedFS/Loki 同级，都属于基础设施容器

## 3. 架构设计

### 3.1 整体架构

```
┌─────────────────────────────────────────────────────────────┐
│                  宿主机 Docker 环境 + 本地端口映射             │
│                                                              │
│  ┌────────────────┐                                         │
│  │  ruoyu-consul  │  ◄── 基础设施容器（8500/8300/8600）      │
│  │  (单节点)       │                                         │
│  └───────┬────────┘                                         │
│          │ HTTP :8500 (KV + Service Query)                   │
│          │ DNS  :8600 (Service Discovery)                    │
│          │ Serf :8301 (LAN Gossip)                           │
│          │                                                   │
│  ┌───────┴─────────────────────────────────────────────┐    │
│  │                    业务服务层                          │    │
│  │                                                      │    │
│  │  ┌──────────┐ ┌──────────┐ ┌──────────┐             │    │
│  │  │ identity │ │ student  │ │ mistake  │ ... (10个)   │    │
│  │  └────┬─────┘ └────┬─────┘ └────┬─────┘             │    │
│  │       │ Steeltoe    │            │                    │    │
│  │       │ ConsulClient│            │                    │    │
│  │       ▼            ▼            ▼                    │    │
│  │  ┌──────────────────────────────────┐               │    │
│  │  │ 启动流程：                        │               │    │
│  │  │ 1. 读本地最小配置（Consul地址）    │               │    │
│  │  │ 2. 从 Consul KV 拉取自己配置      │               │    │
│  │  │ 3. 注册服务 + 健康检查             │               │    │
│  │  │ 4. 正常对外服务                   │               │    │
│  │  └──────────────────────────────────┘               │    │
│  └──────────────────────────────────────────────────────┘    │
└─────────────────────────────────────────────────────────────┘
```

### 3.2 配置分层模型

| 层级 | 存放位置 | 包含内容 | 动态刷新 |
|------|---------|---------|---------|
| **Layer 0 — 本地兜底** | 容器镜像内 `appsettings.json` | 开发默认值、Consul 自身地址 | 否 |
| **Layer 1 — 配置中心** | Consul KV（`config/ruoyu/_global/*` + `config/ruoyu/_shared/{profile}/*` + `config/ruoyu/{service}/{profile}/*`） | 共享入口、基础设施地址、超时、开关、功能标志、服务专属策略；Identity 当前也把 PostgreSQL 密码纳入 KV | ✅ 支持 |
| **Layer 2 — 密钥** | 环境变量 / 文件 | `RSA_MASTER_KEY`、管理员引导密码、App Secret、Consul ACL Token | 否（重启生效） |
| **Layer 3 — CLI 最高优** | 命令行参数 | 调试覆盖 | 否 |

> **当前约束**：项目级共享配置优先进入 Consul；Identity 已明确把 `Database:Provider`、`Database:Name`、`PostgreSql:*`（含密码）和 `Loki:Uri` 迁到 Consul KV。

## 4. Consul 容器部署规格

### 4.1 容器基本信息

| 属性 | 值 |
|------|---|
| 镜像 | `hashicorp/consul:1.20` |
| 容器名 | `ruoyu-consul` |
| 网络 | Docker 默认 bridge（不加入 `ruoyu-net`） |
| 重启策略 | `unless-stopped` |
| 数据目录 | `/consul/data`（宿主机挂载到 `./data/consul`） |
| 配置文件目录 | `/consul/config`（宿主机以单文件挂载 `./server.json` 到 `/consul/config/server.json`） |

### 4.2 端口映射

| 端口 | 协议 | 作用 | 是否需暴露 |
|------|------|------|-----------|
| `8500` | HTTP | Consul API + Web UI | ✅ 宿主机暴露 |
| `8300` | TCP | Server RPC（集群通信，单节点可不用） | ❌ 仅容器间 |
| `8301` | TCP + UDP | LAN Serf（集群 gossip） | ❌ 仅容器间 |
| `8302` | TCP + UDP | WAN Serf（跨数据中心，暂不用） | ❌ 暂不用 |
| `8600` | TCP + UDP | DNS 接口（`<service>.service.consul` 解析） | ❌ 仅容器间 |

> **最小可用配置**：只需映射 `8500` 到宿主机供调试；不额外加入 `ruoyu-net`。

### 4.3 `config/server.json`（人工维护）

> **使用方式**：`config/server.json` 是 Consul Agent 的最终启动配置文件，`start.sh` 直接挂载它到容器内
> `/consul/config/server.json`。脚本不再生成 token，也不再复制模板文件。
>
> **人工配置项**：启用 ACL 时，需手工填写 `acl.tokens.agent`。建议使用不可预测的高熵随机值，
> 至少 128 bit；可直接使用 UUID v4 作为最小样例，或使用更长的 32~64 位十六进制随机串。
> 样例：`8f3b9d8e-6c4d-4f77-9c9a-2f0d5a7f8b31`
>
> **职责边界**：`config/server.json` 仅承载 Consul Agent 自身启动参数（如 datacenter、ACL、bind_addr），
> 不承载业务服务的 KV 配置。`config/kv/` 仅保留需要人工维护的 KV 文件，文件名本身编码目标 key，`start.sh` 在 Consul 启动后自动导入到 `config/ruoyu/...`。

```json
{
  "datacenter": "ruoyu-dc",
  "server": true,
  "bootstrap_expect": 1,
  "ui_config": { "enabled": true },
  "client_addr": "0.0.0.0",
  "bind_addr": "0.0.0.0",
  "data_dir": "/consul/data",
  "log_level": "INFO",
  "enable_syslog": false,
  "acl": {
    "enabled": true,
    "default_policy": "deny",
    "enable_token_persistence": true,
    "tokens": {
      "agent": "8f3b9d8e-6c4d-4f77-9c9a-2f0d5a7f8b31"
    }
  }
}
```

### 4.4 目录结构

```
script/env-script/06-consul/
├── config/
│   ├── server.json                 ← Consul Agent 最终配置（人工维护）
│   └── kv/
│       ├── _global__feature-flags.json                ← 写入 config/ruoyu/_global/feature-flags.json
│       ├── _global__serilog.json                      ← 写入 config/ruoyu/_global/serilog.json
│       ├── _shared__prod__infrastructure.json         ← 写入 config/ruoyu/_shared/prod/infrastructure.json
│       ├── _shared__prod__service-endpoints.json      ← 写入 config/ruoyu/_shared/prod/service-endpoints.json
│       └── QuantumZhou.Identity__prod__database.json  ← 写入 config/ruoyu/QuantumZhou.Identity/prod/database.json
├── data/                           ← Consul Raft 数据（不提交到 git）
├── start.sh
```

### 4.5 `script/env-script/06-consul/start.sh`

启动逻辑：

- **端口配置**：仅支持通过 `CONSUL_PORT` 覆盖宿主机暴露端口，地址固定为 `localhost`
- **配置文件读取**：直接读取 `config/server.json`
- **ACL token 读取**：从 `config/server.json` 的 `acl.tokens.agent` 中提取，并用于 KV 导入请求头
- **数据目录**：Consul Raft 数据写入 `data/`
- **容器配置挂载**：以单文件方式挂载 `config/server.json` 到 `/consul/config/server.json`
- **KV 自动导入**：Consul 启动就绪后，`start.sh` 自动遍历 `config/kv/`，按文件名规则导入缺失的 key：
- `_global__foo.json` → `config/ruoyu/_global/foo.json`
- `_shared__{Profile}__{FileName}.json` → `config/ruoyu/_shared/{Profile}/{FileName}.json`
- `{ServiceName}__{Profile}__{FileName}.json` → `config/ruoyu/{ServiceName}/{Profile}/{FileName}.json`
- **Value 约定**：每个 JSON 文件直接保存“最终配置节”的根对象；运行时按 JSON 实际键展开，不再依赖文件名推导配置节名称
- **后续使用**：其他服务仍通过 `CONSUL_TOKEN` 使用同一个 ACL token

```bash
# 核心逻辑（简化版，完整实现见 start.sh）
CONSUL_PORT="${CONSUL_PORT:-8500}"
CONSUL_HTTP_ADDR="http://localhost:${CONSUL_PORT}"
CONSUL_AGENT_TOKEN="$(sed -n 's/.*"agent"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' "$CONFIG_FILE" | head -n 1)"
docker run -d ... -p "${CONSUL_PORT}:8500" -v "$CONFIG_FILE:/consul/config/server.json" ...
wait_for_consul_ready
seed_kv_if_absent
```

## 5. Consul KV 路径命名规范

### 5.1 根路径结构

```
consul/
├── config/
│   └── ruoyu/                          ← Ruoyu 项目根命名空间
│       ├── _global/                    ← 全局共享（所有服务可读）
│       │   ├── serilog.json            ← 全局日志最小级别 / Override
│       │   └── feature-flags.json      ← 全局功能开关
│       │
│       ├── _shared/                    ← 项目共享（按环境隔离）
│       │   └── prod/
│       │       ├── infrastructure.json   ← 共享基础设施地址（PostgreSql/Loki 等非密钥）
│       │       └── service-endpoints.json ← 跨服务共享入口地址 / Audience / RequireHttpsMetadata
│       │
│       ├── QuantumZhou.Identity/       ← 服务级（按服务名分）
│       │   ├── dev/                    ← 开发环境
│       │   └── prod/                   ← 生产环境
│       │       └── checkin-policy.json ← 仅 Identity 自身生效的策略
│       │
│       ├── ruoyu.student/
│       │   └── prod/
│       ├── ruoyu.mistake/
│       ├── ruoyu.homework/
│       ├── ruoyu.questionbank/
│       ├── ruoyu.vocabulary/
│       ├── ruoyu.doclibrary/
│       ├── ruoyu.userportal/
│       ├── ruoyu.teacherportal/
│       ├── ruoyu.assistantportal/
│       └── ruoyu.adminportal/
│
└── service/                            ← 服务注册（由客户端自动写入，不手动维护）
    └── {service-id}/
        ├── address
        ├── port
        └── tags
```

### 5.2 路径规则

| 规则 | 说明 | 示例 |
|------|------|------|
| 命名空间固定 | `config/ruoyu/` 为全局前缀，避免未来与其他项目混用 | `config/ruoyu/...` |
| 分层优先级 | 优先 `_global`，其次 `_shared/{profile}`，最后才是服务级路径 | `config/ruoyu/_shared/prod/...` |
| 服务名匹配镜像/脚本 | 服务级 KV 路径中的服务名与构建脚本的 `build.sh` 命名一致 | `ruoyu.student` 对应 `03-student.build.sh` |
| 环境隔离 | `_shared` 和服务级路径必须带 profile 段（dev / testing / prod） | `_shared/prod/...` |
| 文件名有语义 | 一个文件一个主题，不混合 | `infrastructure.json` / `feature-flags.json` |
| Value 格式 | JSON 字符串，且根对象直接使用真实配置键 | `{"Loki":{"Uri":"http://ruoyu-loki:3100"}}` |

## 6. 服务注册规范

### 6.1 注册元数据

| 字段 | 值 | 说明 |
|------|---|------|
| Service Name | `ruoyu-{servicename}` | 如 `ruoyu-identity` |
| Service ID | `ruoyu-{servicename}-{instance}` | 如 `ruoyu-identity-0`；多实例时递增 |
| Tags | `["dotnet", "http", "v1"]` | 便于按标签过滤查询 |
| Address | 容器 IP | 自动获取 |
| Port | 5002 等 | Kestrel 监听端口 |
| Health Check | `http://容器IP:端口/health` | 5s 间隔，2s 超时，连续 3 次失败摘除 |

### 6.2 调用方查询方式

| 场景 | 查询方式 | 示例 |
|------|---------|------|
| .NET HttpClient / gRPC | Steeltoe Discovery（自动 LB） | `IDiscoveryClient.GetInstances("ruoyu-identity")` |
| Shell 脚本 / 调试 | HTTP API | `curl http://localhost:8500/v1/catalog/service/ruoyu-identity` |

## 7. .NET 客户端集成规格

### 7.1 NuGet 包清单

| 包名 | 作用 | 适用服务 | 当前状态 |
|------|------|---------|---------|
| ~~`Steeltoe.Configuration.Consul`~~ | 从 Consul KV 加载配置到 `IConfiguration` | **所有服务** | ❌ NuGet 不存在（Steeltoe 4.x 未提供 Consul KV 配置加载包） |
| `Steeltoe.Discovery.Consul` (4.2.0) | 服务注册 + 客户端服务发现 | **所有对外提供服务的服务** | ✅ 当前阶段唯一可用包 |
| `Steeltoe.Management.Endpoint` | `/health` `/actuator` 健康检查端点 | **所有 HTTP 服务** | 未引入（Identity 已有 `/health` 端点） |

> **当前阶段范围**：
> - `Identity` 已落地自研 HTTP KV Loader，按 `_global` → `_shared/{profile}` → `{service}/{profile}` 顺序拉取并合并到 `IConfiguration`
> - 服务注册仍使用 `Steeltoe.Discovery.Consul 4.2.0`
> - 其余服务暂未接入 KV Loader，后续按同一约定扩展
> - 独立模式（`CONSUL_MODE=Off`）仍保持无任何 Consul 调用

### 7.2 `Program.cs` 最小集成模板

> **当前阶段**：仅服务发现（KV 配置加载未实现）。完整模板保留作为未来扩展目标。

```csharp
using Steeltoe.Discovery.Consul;

var builder = WebApplication.CreateBuilder(args);

// ==================== 配置加载 ====================
builder.Configuration
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
    .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: true)
    .AddEnvironmentVariables("RUOYU_");

// Consul KV 配置加载
// Steeltoe.Configuration.Consul 包在 NuGet 上不存在（Steeltoe 4.x 未提供）。
// 当前阶段：Identity 使用自研 HTTP KV Loader，把 _global/_shared/service 三层快照合并到 IConfiguration。
builder.Configuration.AddConsulIfEnabled(builder.Configuration);

// ==================== 服务注册 ====================
builder.Services.AddConsulDiscoveryIfEnabled(builder.Configuration);

var app = builder.Build();
app.MapHealthChecks("/health");
app.Run();
```

### 7.3 强类型配置 + 动态刷新

```csharp
// 定义选项类
public record DownstreamServiceOptions
{
    public string IdentityAddress { get; init; } = "http://localhost:5002";
    public string StudentGrpcAddress { get; init; } = "http://localhost:5005";
    public int ConnectTimeoutSeconds { get; init; } = 5;
    public int MaxRetryAttempts { get; init; } = 3;
}

// 绑定
builder.Services.AddOptions<DownstreamServiceOptions>()
    .Bind(builder.Configuration.GetSection("Downstream"))
    .ValidateDataAnnotations()
    .ValidateOnStart();

// 注入使用（IOptionsMonitor 支持热更新）
builder.Services.AddSingleton(sp =>
{
    var monitor = sp.GetRequiredService<IOptionsMonitor<DownstreamServiceOptions>>();
    var opt = monitor.CurrentValue;  // Consul KV 变更后自动刷新
    var channel = GrpcChannel.ForAddress(opt.StudentGrpcAddress);
    return new StudentGrpcServiceClient(channel);
});
```

## 8. 启动流程改造

### 8.1 改造前（现状）

```
start-api.sh
├── -e RSA_MASTER_KEY=xxx            ← 密钥
├── -e IdentityService__Authority=http://ruoyu-identity:5002   ← 下游地址（硬编码）
├── -e StudentGrpc__Url=http://ruoyu-student:5005              ← 下游地址（硬编码）
├── -e Loki__Uri=http://ruoyu-loki:3100                        ← 下游地址（硬编码）
├── -e FeatureFlag__EnableXxx=true                             ← 功能开关
└── -e CheckIn__Policy=xxx                                     ← 业务配置
```

**问题**：每加一个下游依赖，要改脚本；每加一个开关，要改脚本。

### 8.2 改造后

```
start-api.sh
├── -e CONSUL_HOST=host.docker.internal        ← 新：配置中心地址（唯一新增）
├── -e CONSUL_SERVICE_NAME=QuantumZhou.Identity ← 新：服务名
├── -e ASPNETCORE_ENVIRONMENT=Production       ← 已有（决定加载 dev 还是 prod 配置）
│
├── -e RSA_MASTER_KEY=xxx                      ← 保留：启动密钥仍走环境变量 / 文件
└── 数据库与 Loki 等运行配置 → 全部迁移到 Consul KV
```

**收益**：共享基础设施地址、共享服务入口、全局开关等从脚本抽离到 Consul；新增配置优先改 Consul KV，不动服务脚本。

### 8.3 启动时序

```
1. 容器启动
   │
2. 进程启动
   │
3. 读取本地最小配置
   ├── appsettings.json（开发默认值）
   └── appsettings.Production.json（生产兜底）
   │
4. 读取 CONSUL_HOST / CONSUL_SERVICE_NAME（环境变量）
   │
5. 尝试连接 Consul KV
   ├── 成功 → 依次拉取 `_global`、`_shared/{Profile}`、`{ServiceName}/{Profile}` → 合并到 IConfiguration
   │         ↓
   │    注册服务到 Consul Catalog + 开启 Health Check
   │         ↓
   │    正常对外服务
   │
   └── 失败（Consul 不可达）
       ├── FailFast=false → 使用本地缓存兜底启动
       └── 日志告警 + 后台持续重试连接 Consul
```

## 9. 配置迁移清单

### 9.1 各服务配置迁移矩阵

| 服务 | 当前配置位置 | 迁移目标 KV 路径 | 优先级 |
|------|------------|-----------------|--------|
| **所有服务 / 门户** | `IdentityService__Authority` env / appsettings | `config/ruoyu/_shared/prod/service-endpoints.json` | P0 |
| **所有服务** | `LOKI_URI` / Loki 地址 | `config/ruoyu/_shared/prod/infrastructure.json` | P0 |
| **使用 PostgreSQL 的服务** | DB Host / Port / Username / Password | `config/ruoyu/_shared/prod/infrastructure.json` | P0 |
| **Identity** | `Database:Provider` / `Database:Name` | `config/ruoyu/QuantumZhou.Identity/prod/database.json` | P0 |
| **Identity** | `FeatureFlags` appsettings | `config/ruoyu/_global/feature-flags.json` | P1 |
| **所有服务** | 统一日志最小级别 / Override | `config/ruoyu/_global/serilog.json` | P0 |
| **多个消费方** | `DocLibrary__Url` / `StudentLearningService__*` 等共享下游入口 | `config/ruoyu/_shared/prod/service-endpoints.json` | P1 |
| **单服务专属策略** | 仅某服务自身使用的业务策略 | `config/ruoyu/{ServiceName}/prod/*.json` | P2 |
| **所有服务** | `RSA_MASTER_KEY` 等密钥 | 保留在环境变量，不迁移 | - |

### 9.2 不迁移项（保留现状）

| 配置类型 | 原因 |
|---------|------|
| `RSA_MASTER_KEY`、管理员引导密码、AppSecret | 启动密钥，仍保留环境变量 / 文件 |
| ASPNETCORE_URLS / 端口绑定 | 与容器强绑定，不需要集中管理 |

## 10. 密钥安全策略（当前阶段）

> 暂不上 Vault，采用"环境变量 + ACL"的折中方案。

| 安全措施 | 说明 |
|---------|------|
| **Identity 业务配置进 KV** | `Database:Provider`、`Database:Name`、`PostgreSql:*`（含密码）、`Loki:Uri` 已迁入 Consul KV |
| **Consul ACL 启用** | `acl.enabled=true`，匿名 token 只读空，写操作需分配 token |
| **ACL agent token 配置** | `config/server.json` 直接保存 `acl.tokens.agent`，由人工填写固定值。建议使用至少 128 bit 的高熵随机值，最小样例可用 UUID v4；`start.sh` 不再自动生成或持久化 token |
| **服务端 ACL token 传递** | 业务服务只能通过部署侧显式传入 `CONSUL_TOKEN`。Identity 服务通过 `CONSUL_TOKEN` 环境变量读取 ACL token，`ConsulOptions.Bind()` 注入到 `Consul:Token` 配置节，Steeltoe 客户端自动绑定使用；只有 `script/env-script/06-consul/start.sh` 这种 Consul 自身脚本才允许读取 `config/server.json` 并携带 `X-Consul-Token` header |
| **Consul 8500 端口不暴露公网** | 仅映射到宿主机 localhost，不绑定 0.0.0.0:8500 到公网网卡 |
| **KV 写权限 token 分级** | 管理员 token（全读写）、部署 token（写）、服务 token（读自己的命名空间） |
| **运行时配置隔离** | 脚本目录下仅保留 `data/` 作为运行时数据；`config/` 只保留人工维护的配置文件 |

## 11. 回滚预案

| 故障场景 | 检测方式 | 应对策略 |
|---------|---------|---------|
| **Consul 容器挂了** | 服务日志出现 `Consul request failed` | Consul 单容器恢复即可；不可达期间服务用本地缓存兜底运行 |
| **Consul KV 数据损坏** | 配置获取返回异常值 | Consul `snapshot save/restore` 恢复；不可逆则从 Git 配置备份重建 |
| **配置推送 typo** | `ValidateOnStart` 启动失败（强类型验证） | 代码层已兜底（`ValidateOnStart` 会阻止启动）→ 先合成校验再写入 |
| **Consul 与本地不一致** | 监控告警 / 业务异常 | `consul kv delete` 删除错误 key → 重新推送正确值 |
| **全量回滚到无 Consul 模式** | 致命 Consul bug | 当前不再维护 Identity `start.sh` 的无 Consul 分支；如需回滚，需显式恢复脚本和文档中的本地配置注入方案 |

## 12. 验证清单（实施完成后逐项验证）

| # | 验证项 | 验证方法 | 期望结果 | 当前阶段 |
|---|-------|---------|---------|---------|
| V1 | Consul 容器可启动 | `docker run` 查看日志，访问 `http://localhost:8500` | UI 正常，无报错 | ✅ |
| V2 | KV 读写 | 运行 `script/env-script/06-consul/start.sh` 或手动 `consul kv put config/ruoyu/_global/test hello` → `consul kv get ...` | 写入读取一致 | ⚠️ KV 导入可用，但应用层不自动加载 KV 到 IConfiguration |
| V3 | 服务注册成功 | 启动 Identity，查看 Consul UI Services | `ruoyu-identity` 出现在列表 | ✅（CONSUL_MODE=On 时） |
| V4 | 服务发现查询 | `curl http://localhost:8500/v1/catalog/service/ruoyu-identity` | 返回已注册实例列表 | ✅ |
| V5 | 配置热更新 | 修改 Consul KV 中的功能标志 → 观察服务行为变化 | 无需重启服务，行为即时变化 | ❌ 暂未支持（KV 加载未实现） |
| V6 | 健康检查生效 | 停止 Identity 容器 → 观察 Consul UI | 服务状态从 passing → critical | ✅ |
| V7 | 兜底启动 | 停止 Consul 容器 → 启动任意服务 | 服务能启动（使用本地缓存），日志有告警 | ✅（独立模式默认行为） |
| V8 | Steeltoe Discovery | 通过 `IDiscoveryClient` 查询下游服务 | 返回健康实例列表 | ✅ |
| V9 | ACL 生效 | 无 token 尝试写入 KV | 返回 403 | ✅（Consul 内置） |
| V10 | 配置环境隔离 | 同一 key 在 dev / prod 下读取 | 返回不同环境的值 | ❌ 暂未支持（KV 加载未实现） |

## 13. 风险与缓解

| 风险 | 概率 | 影响 | 缓解 |
|------|------|------|------|
| Steeltoe 与 .NET 8 兼容性 | 低 | 高 | Steeltoe 4.0 已官方支持 .NET 8；先在试点服务（Identity）验证 |
| Consul 单节点数据丢失 | 低 | 中 | 启用 Consul 自动快照（每日）+ 宿主机挂载数据目录备份 |
| 启动时 Consul 不可达 | 中 | 低 | `FailFast=false` + 本地缓存兜底；Consul 容器启动顺序优先于业务服务 |
| 团队学习成本 | 中 | 低 | 本 Steeltoe 集成模板已固化；新服务直接 copy-paste |
| KV 路径规范违反 | 中 | 低 | 第 5 章节路径规范 + Code Review 把关；后续可写 lininter 校验 |

## 14. 工作量估计

| 阶段 | 任务 | 人天 |
|------|------|------|
| **阶段 1：基础设施** | Consul 容器脚本 + 配置 + ACL + 启动验证 | 0.5 |
| **阶段 2：试点集成** | Identity 服务改造（Program.cs + HealthCheck + 服务注册） | 1 |
| **阶段 3：脚手架固化** | 抽取 Steeltoe 公共扩展方法 / 共享类库 | 0.5 |
| **阶段 4：批量迁移** | 其余 9 个服务逐个集成（每个 ~0.5 天） | 5 |
| **阶段 5：配置迁移** | 把现有 env / appsettings 中的配置迁到 Consul KV | 2 |
| **阶段 6：端到端验证** | 按验证清单 V1-V10 全量测试 | 1 |
| **合计** | | **~10 人天** |

> 可在非关键路径上并行执行（阶段 2 试点完成后，阶段 4 多人并行）。

## 15. 参考

- [Steeltoe 官方文档](https://docs.steeltoe.io)
- [Steeltoe.Configuration.Consul NuGet](https://www.nuget.org/packages/Steeltoe.Configuration.Consul)
- [Steeltoe.Discovery.Consul NuGet](https://www.nuget.org/packages/Steeltoe.Discovery.Consul)
- [Consul 官方文档](https://developer.hashicorp.com/consul)
- [Consul KV API](https://developer.hashicorp.com/consul/api-docs/kv)
- [Consul 服务发现](https://developer.hashicorp.com/consul/docs/discovery/services)
- [IOptionsMonitor .NET 文档](https://learn.microsoft.com/en-us/dotnet/api/microsoft.extensions.options.ioptionsmonitor-1)
- 项目现状文档：`script/env-script/` 下现有基础设施启动脚本（Postgres/SeaweedFS/Loki/Grafana） 
