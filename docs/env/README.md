# env — 环境与部署文档

> 本项目（Ruoyu.Study）部署、基础设施、环境配置相关的平台级文档。

## 文档索引

| 文档 | 内容 | 状态 |
|------|------|------|
| [consul.md](./consul.md) | Consul 服务发现 + 配置中心集成方案（ADR + 实现规格 + 迁移清单） | 决策已接受，待实施 |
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

## 相关规则

- `AGENTS.md` — 仓库级执行与验证契约
- `.agent/rules/documentation-policy.md` — 文档权威位置与同步条件
- `.agent/rules/coding-policy.md` — 后端、前端与依赖约束
