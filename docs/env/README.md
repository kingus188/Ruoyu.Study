# env — 环境与部署文档

> 本项目（Ruoyu.Study）部署、基础设施、环境配置相关的平台级文档。

## 文档索引

| 文档 | 内容 | 状态 |
|------|------|------|
| [consul.md](./consul.md) | Consul 服务发现 + 配置中心集成方案（ADR + 实现规格 + 迁移清单） | 决策已接受，待实施 |

## 关联目录

- `script/env-script/` — 基础设施容器启动脚本（Postgres / SeaweedFS / OpenSearch / Loki / Grafana / **Consul**）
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

## 相关规则

- `.agent/rules/30-backend-routing.md` — 后端任务路由（涉及 Program.cs 配置改造时参考）
- `.agent/rules/docs-structure-policy.md` — 文档结构约定
