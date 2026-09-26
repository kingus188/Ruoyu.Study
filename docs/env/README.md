# env — 环境与部署文档

> 本项目（Ruoyu.Study）部署、基础设施、环境配置相关的平台级文档。

## 文档索引

| 文档 | 内容 | 状态 |
|------|------|------|
| [consul.md](./consul.md) | Consul 服务发现 + 配置中心集成方案（ADR + 实现规格 + 迁移清单） | 已实施 |

## 关联目录

- `script/env-script/` — 基础设施容器启动脚本（Postgres / SeaweedFS / OpenSearch / Loki / Grafana / Consul）
- `script/build-script/` — 微服务与应用容器构建脚本
- `tests/e2e/` — 生产同构测试环境 E2E case

## 基础设施容器清单

| 编号 | 脚本 | 组件 | 容器名 | 端口 |
|------|------|------|--------|------|
| 01 | `script/env-script/01-postgres/start.sh` | PostgreSQL 15 | `ruoyu-postgres` | 5432 |
| 02 | `script/env-script/02-seaweedfs/start.sh` | SeaweedFS | `ruoyu-seaweedfs` | 8333 |
| 03 | `script/env-script/03-opensearch/start.sh` | OpenSearch 2.19 | `ruoyu-opensearch` | 9200 |
| 04 | `script/env-script/04-loki/start.sh` | Loki 3.7 | `ruoyu-loki` | 3100 |
| 05 | `script/env-script/05-grafana/start.sh` | Grafana 12 | `ruoyu-grafana` | 3000 |
| **06** | `script/env-script/06-consul/start.sh` | **Consul 2.0.0** | **`ruoyu-consul`** | **8500** |

## SeaweedFS 部署约定

- `02-seaweedfs/start.sh` 通过 `${SEAWEEDFS_S3_PORT:-8333}:8333` 发布 S3 端口；不在脚本中绑定固定宿主机 IP。
- S3 身份和权限来自同目录的 `s3.json`，以只读方式挂载到 `/etc/seaweedfs/s3.json`。
- 应用后端从 Consul 的 `Oss:InternalEndpoint` 读取实际连接地址；同机 Docker 环境可使用 `ruoyu-seaweedfs:8333`，独立服务器部署使用服务器 IP 和发布端口。
- 公网 `/oss/` 访问不直接暴露给业务服务，由 User Web Nginx 统一反向代理。详见 [ADR-0003](../adr/0003-separate-internal-oss-access-from-public-presigned-routing.md)。

## 局域网独立宿主机约定

- PostgreSQL、SeaweedFS、OpenSearch、Loki、Consul 等基础设施可以集中部署在局域网独立宿主机；各启动脚本发布 host 端口，不要求加入业务容器的 `ruoyu-net`。
- `01-postgres/start.sh` 发布 `5432:5432`，数据库消费方从 Consul `PostgreSql:Host/Port` 获取地址。
- Identity 由独立的 SignaCore 提供。Ruoyu.Study 在 Consul `IdentityService` 中维护消费方 Authority、独立 Issuer、迁移期附加 Issuer、Audience、metadata HTTPS 和 clock skew；默认使用 HTTPS，显式 HTTP 部署必须同时在 SignaCore 与 Ruoyu 信任快照中启用。App 凭据仍由各 Portal 的部署 secret 注入。
- 仓库 KV 文件中的 `192.168.100.10` 是不可直接用于生产的示例地址；部署时必须在目标服务器 seed 文件和 Consul live KV 中替换为实际局域网地址。
- `shared.json` 统一承载 PostgreSQL、SeaweedFS、OpenSearch 和 Loki 的内部地址；`service-endpoints.json` 统一承载 Identity 消费方信任契约以及 Student、Mistake、Homework、StructaDoc 等服务地址（原含 DocLibrary，已随 ADR-0012 迁出为外部仓库 Doctheca；其 `DocLibraryService` 占位键仍保留供 Assistant Portal 规划模块）。SignaCore 的 bootstrap 文件与数据库设置不放入 Ruoyu KV。
- Consul 启动脚本以 `cas=0` 只创建不存在的 KV。修改 seed 文件后，重启 Consul不会覆盖已有 live KV；已有环境必须显式更新 live KV，并重启读取该配置的业务服务。

## 相关规则

- `AGENTS.md` — 仓库级执行与验证契约
- `.agent/rules/documentation-policy.md` — 文档权威位置与同步条件
- `.agent/rules/coding-policy.md` — 后端、前端与依赖约束
