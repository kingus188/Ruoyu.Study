# 部署与 Consul 接入

## 构建与部署

- Dockerfile：`src/Host/Dockerfile`
- 部署脚本：`start.sh`

## 服务端口

| 端口 | 协议 | 用途 |
|------|------|------|
| 5009（容器内固定） | HTTP | 作业服务唯一端口（Normal 9 + PeriodicCheckIn 5 HTTP 端点） |
| host 映射端口 | — | host 访问容器服务的映射端口（`start.sh` 的 `Port` 变量，`-p ${Port}:5009`） |

> **HTTP 监听端口固定为 5009**：硬编码在 `Program.cs` 的 `ConfigureKestrel` 中，不通过配置键 `Endpoints:Http` 读取，启动脚本也不再注入 `Endpoints__Http` 环境变量。host 端口映射通过 `start.sh` 的 `Port` 变量控制。

> 协议策略遵循 [ADR-003](../overview/ADR-003-homework-webapi-only.md)：WebAPI-Only，gRPC 端口 5008 已于 2026-07-12 下线。

## Consul 接入

`ruoyu.homework` 现在固定接入 Consul，通过 `ruoyu.common` 下的共享 Consul 代码读取共享配置并注册服务。

共享 Consul 配置承载：

- `config/ruoyu/shared.json`
  - `PostgreSql:Host`
  - `PostgreSql:Port`
  - `PostgreSql:Username`
  - `PostgreSql:Password`
- `config/ruoyu/service-endpoints.json`
  - `IdentityService:Authority`
  - `IdentityService:Audience`
  - `IdentityService:RequireHttpsMetadata`

服务私有配置仍保留在 Homework 自身：

- `Database:Name=ruoyu_study_homework`

> HTTP 监听端口固定为 5009，不再通过 `Endpoints:Http` 配置。

## 环境变量

| 变量 | 默认值 | 说明 |
|------|--------|------|
| `CONSUL_HTTP_ADDR` | `host.docker.internal:8500` | Consul HTTP API 地址 |
| `CONSUL_TOKEN` | （空） | Consul ACL token（启用 ACL 时必需） |
| `CONSUL_KV_PREFIX` | `config/ruoyu` | Consul 共享 KV 前缀 |
| `CONSUL_CACHE_DIR` | `./data/consul` | Consul 本地缓存目录 |

> 启动脚本不再注入完整 PostgreSQL 连接串和 `IdentityService:*`，这些共享配置全部从 Consul 获取。

## 数据库模式

Homework 服务使用 PostgreSQL 作为唯一数据库，连接串由 `SharedPostgreSqlConnectionStringFactory.BuildOrFallback` 构建。

运行时连接串由以下两部分拼合得到：

- 共享 Consul 配置：`PostgreSql:Host/Port/Username/Password`
- 服务私有配置：`Database:Name=ruoyu_study_homework`

本地开发的 `ConnectionStrings:Default` 仅保留无密码的 PostgreSQL dev 连接串作为 Consul 兜底。

## 启动脚本约束

`start.sh` 现在只保留：

- `CONSUL_HTTP_ADDR`
- `CONSUL_TOKEN`
- `Database__Name`
- `Port`（host 端口映射变量，`-p ${Port}:5009`）

Docker 启动命令必须包含：

```bash
--add-host=host.docker.internal:host-gateway
```

用于 Linux Docker 容器访问宿主机上的 Consul。
