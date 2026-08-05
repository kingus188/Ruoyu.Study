# env — 环境与部署文档

> 本项目（Ruoyu.Study）部署、基础设施、环境配置相关的平台级文档。

## 文档索引

| 文档 | 内容 | 状态 |
|------|------|------|
| [consul.md](./consul.md) | Consul 服务发现 + 配置中心集成方案（ADR + 实现规格 + 迁移清单） | 已实施 |
| [../development/jenkins-setup.md](../development/jenkins-setup.md) | Jenkins CI/CD 搭建指南（容器化部署、JCasC 自动配置、凭据清单、触发器、冒烟判定） | 已实施 |

## 关联目录

- `script/env-script/` — 基础设施容器启动脚本（Postgres / SeaweedFS / OpenSearch / Loki / Grafana / Consul / Jenkins）
- `script/build-script/` — 微服务与应用容器构建脚本
- `tests/integration/scripts/` — E2E 测试环境管理脚本（start-all / stop-all）

## 基础设施容器清单

| 编号 | 脚本 | 组件 | 容器名 | 端口 |
|------|------|------|--------|------|
| 01 | `script/env-script/01-postgres/start.sh` | PostgreSQL 15 | `ruoyu-postgres` | 5432 |
| 02 | `script/env-script/02-seaweedfs/start.sh` | SeaweedFS | `ruoyu-seaweedfs` | 8333 |
| 03 | `script/env-script/03-opensearch/start.sh` | OpenSearch 2.19 | `ruoyu-opensearch` | 9200 |
| 04 | `script/env-script/04-loki/start.sh` | Loki 3.7 | `ruoyu-loki` | 3100 |
| 05 | `script/env-script/05-grafana/start.sh` | Grafana 12 | `ruoyu-grafana` | 3000 |
| **06** | `script/env-script/06-consul/start.sh` | **Consul 2.0.0** | **`ruoyu-consul`** | **8500** |
| **07** | `script/env-script/07-jenkins/start.sh` | **Jenkins 2.568.1 LTS**（含 docker CLI + .NET 8 SDK + JCasC） | **`ruoyu-jenkins`** | **8080 / 50000** |

## SeaweedFS 部署约定

- `02-seaweedfs/start.sh` 通过 `${SEAWEEDFS_S3_PORT:-8333}:8333` 发布 S3 端口；不在脚本中绑定固定宿主机 IP。
- S3 身份和权限来自同目录的 `s3.json`，以只读方式挂载到 `/etc/seaweedfs/s3.json`。
- 应用后端从 Consul 的 `Oss:InternalEndpoint` 读取实际连接地址；同机 Docker 环境可使用 `ruoyu-seaweedfs:8333`，独立服务器部署使用服务器 IP 和发布端口。
- 公网 `/oss/` 访问不直接暴露给业务服务，由 User Web Nginx 统一反向代理。详见 [ADR-0003](../adr/0003-separate-internal-oss-access-from-public-presigned-routing.md)。

## 局域网独立宿主机约定

- PostgreSQL、SeaweedFS、OpenSearch、Loki、Consul 等基础设施可以集中部署在局域网独立宿主机；各启动脚本发布 host 端口，不要求加入业务容器的 `ruoyu-net`。
- `01-postgres/start.sh` 发布 `5432:5432`，数据库消费方从 Consul `PostgreSql:Host/Port` 获取地址。
- Identity 位于独立仓库，Ruoyu.Study 只在 Consul `IdentityService:Authority` 中维护其可达 HTTP 地址。
- 仓库 KV 文件中的 `192.168.100.10` 是不可直接用于生产的示例地址；部署时必须在目标服务器 seed 文件和 Consul live KV 中替换为实际局域网地址。
- `shared.json` 统一承载 PostgreSQL、SeaweedFS、OpenSearch 和 Loki 的内部地址；`service-endpoints.json` 统一承载 Identity、Student、Mistake、Homework、DocLibrary、doc-converter 等服务地址。
- Consul 启动脚本以 `cas=0` 只创建不存在的 KV。修改 seed 文件后，重启 Consul不会覆盖已有 live KV；已有环境必须显式更新 live KV，并重启读取该配置的业务服务。

## 相关规则

- `AGENTS.md` — 仓库级执行与验证契约
- `.agent/rules/documentation-policy.md` — 文档权威位置与同步条件
- `.agent/rules/coding-policy.md` — 后端、前端与依赖约束
