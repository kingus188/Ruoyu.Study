# 部署与 Consul 接入

## 构建与部署

- Dockerfile：`src/Host/Dockerfile`
- 部署脚本：`start.sh`

## 服务端口

| 端口 | 协议 | 用途 |
|------|------|------|
| 5009（容器内固定） | HTTP | 作业服务唯一 HTTP 端口 |
| host 映射端口 | — | host 访问容器服务的映射端口（`start.sh` 的 `Port` 变量，`-p ${Port}:5009`） |

> **HTTP 监听端口固定为 5009**：硬编码在 `Program.cs` 的 `ConfigureKestrel` 中，不通过配置键 `Endpoints:Http` 读取，启动脚本也不再注入 `Endpoints__Http` 环境变量。host 端口映射通过 `start.sh` 的 `Port` 变量控制。

> 协议策略遵循 [ADR-003](../overview/ADR-003-homework-webapi-only.md)：WebAPI-Only，gRPC 端口 5008 已于 2026-07-12 下线。

## Consul 接入

`ruoyu.homework` 通过 `ruoyu.common` 下的共享 Consul 代码在进程启动时读取共享配置；当前不向 Consul Catalog 注册服务。

共享 Consul 配置承载：

- `config/ruoyu/shared.json`
  - `PostgreSql:Host`
  - `PostgreSql:Port`
  - `PostgreSql:Username`
  - `PostgreSql:Password`
- `config/ruoyu/service-endpoints.json`
  - `HomeworkService:Url`（供 User Portal、Teacher Portal 调用 Homework）

Homework 当前不验证用户 JWT，也不直接调用 SignaCore，因此不读取 `IdentityService:*`。身份由调用它的 Portal BFF 处理。

服务私有配置仍保留在 Homework 自身：

- `Database:Name=ruoyu_study_homework`

> HTTP 监听端口固定为 5009，不再通过 `Endpoints:Http` 配置。

## 环境变量

| 变量 | 默认值 | 说明 |
|------|--------|------|
| `CONSUL_HTTP_ADDR` | `192.168.100.10:8500` | Consul HTTP API 地址；仓库值是示例内网地址，部署时替换为实际地址 |
| `CONSUL_TOKEN` | （空） | Consul ACL token（启用 ACL 时必需） |
| `CONSUL_KV_PREFIX` | `config/ruoyu` | Consul 共享 KV 前缀 |
| `CONSUL_CACHE_DIR` | `./data/consul` | Consul 本地缓存目录 |

> 启动脚本不注入完整 PostgreSQL 连接串；共享数据库配置从 Consul 获取。Homework 没有 `IdentityService:*` 运行时依赖。

## 数据库模式

Homework 服务使用 PostgreSQL 作为唯一数据库，连接串由 `SharedPostgreSqlConnectionStringFactory.BuildOrFallback` 构建。

运行时连接串由以下两部分拼合得到：

- 共享 Consul 配置：`PostgreSql:Host/Port/Username/Password`
- 服务私有配置：`Database:Name=ruoyu_study_homework`

本地开发的 `ConnectionStrings:Default` 仅保留无密码的 PostgreSQL dev 连接串作为 Consul 兜底。

### 批注存储升级

部署包含 ADR-0007 的版本时无需手工执行 SQL。Homework 启动初始化会先把旧 `homework_annotation_revision` 当前指针对应的 `document_json` 迁入 `homework_annotation`，填充 `edit_token` 和最近保存教师，再删除旧 Revision 表及 `current_revision_id/current_revision_number` 列。升级前仍应按常规流程备份 `ruoyu_study_homework`；应先确认 Homework 健康后再更新调用方。

### Normal 批阅方案升级

部署包含灵活批阅方案的版本时无需手工执行 SQL。Homework 启动初始化会幂等新增 `homework.grading_type`、`homework.max_score` 和 `homework_detail.grade_value`，把历史 Normal 作业回填为 `Points / 100`，并把历史 `score` 复制到 `grade_value`。旧 `score` 列继续保留；升级前仍应备份 `ruoyu_study_homework`，并先确认 Homework 健康后再部署 Teacher Portal 与 User Web。

## 启动脚本约束

`start.sh` 只保留：

- `CONSUL_HTTP_ADDR`
- `CONSUL_TOKEN`
- `Database__Name`
- `Port`（host 端口映射变量，`-p ${Port}:5009`）

Homework 容器使用 Docker 默认 bridge 网络，不再加入 `ruoyu-net`，也不再依赖 Docker 容器名访问 Consul。部署时必须保证容器能够访问 `CONSUL_HTTP_ADDR` 指向的局域网地址。

调用方通过 Consul `config/ruoyu/service-endpoints.json` 中的 `HomeworkService:Url` 访问 Homework。跨主机部署时该值必须是调用方可达的局域网 IP 和 host 映射端口，例如：

```json
{
  "HomeworkService": {
    "Url": "http://192.168.100.10:5009"
  }
}
```

Consul 初始化脚本使用 `cas=0`，只创建尚不存在的 KV。修改初始化 JSON 不会覆盖已有值；迁移时还需更新实时 KV。User Portal API 和 Teacher Portal API 在启动时读取该配置，因此实时 KV 更新后需要重启这两个调用方。

部署后的冒烟检查应在 Homework 目标宿主机上通过 host 映射端口访问，默认地址为 `http://127.0.0.1:5009/`；跨服务业务验证见 [`docs/deploy-test/`](../../../../../docs/deploy-test/README.md)。

## Assignment image cleanup

Homework calls Student through `StudentService:Url` for durable image cleanup.
Use the shared Consul service endpoint or an environment override appropriate to
the runtime network. Upgrade order, additive schema and rollback constraints are
in [attachment storage](../database/tables/homework_attachment.md#upgrade-and-rollout).
