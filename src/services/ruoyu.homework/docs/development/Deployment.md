# 部署与 Consul 接入

## 构建与部署

- Dockerfile：`src/Host/Dockerfile`
- 部署脚本：`start.sh`

## 服务端口

| 端口 | 协议 | 用途 |
|------|------|------|
| 5008 | gRPC | 作业服务（**deprecated**，存量 9 RPC 迁移窗口期保留） |
| 5009 | HTTP | 作业服务 HTTP（唯一长期协议） |

> 协议策略遵循 [ADR-003](../overview/ADR-003-homework-webapi-only.md)：新能力只走 HTTP，gRPC 5008 仅保留存量兼容窗口。

## Consul 接入

`ruoyu.homework` 现在固定接入 Consul，通过 `ruoyu.common` 下的共享 Consul 代码读取共享配置并注册服务。

共享 Consul 配置承载：

- `config/ruoyu/infrastructure.json`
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
- `Endpoints:Grpc=5008`
- `Endpoints:Http=5009`

## 环境变量

| 变量 | 默认值 | 说明 |
|------|--------|------|
| `CONSUL_HTTP_ADDR` | `host.docker.internal:8500` | Consul HTTP API 地址 |
| `CONSUL_TOKEN` | （空） | Consul ACL token（启用 ACL 时必需） |
| `CONSUL_KV_PREFIX` | `config/ruoyu` | Consul 共享 KV 前缀 |
| `CONSUL_CACHE_DIR` | `./data/consul` | Consul 本地缓存目录 |

> 启动脚本不再注入完整 PostgreSQL 连接串和 `IdentityService:*`，这些共享配置全部从 Consul 获取。

## 数据库模式

Homework 代码仍兼容 SQLite 与 PostgreSQL 两种连接串判定方式，但容器部署默认使用 PostgreSQL。

运行时连接串由以下两部分拼合得到：

- 共享 Consul 配置：`PostgreSql:Host/Port/Username/Password`
- 服务私有配置：`Database:Name=ruoyu_study_homework`

本地开发如需 SQLite，仍可直接在 `appsettings.json` 中保留 `ConnectionStrings:Default=Data Source=...`，不经过 Consul。

## 启动脚本约束

`start.sh` 现在只保留：

- `CONSUL_HTTP_ADDR`
- `CONSUL_TOKEN`
- `Endpoints__Grpc`
- `Endpoints__Http`
- `Database__Name`

Docker 启动命令必须包含：

```bash
--add-host=host.docker.internal:host-gateway
```

用于 Linux Docker 容器访问宿主机上的 Consul。
