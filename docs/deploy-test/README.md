# 远程部署与测试入口

本目录负责 Debian 目标机上的镜像重建、服务启动和部署排查；生产同构环境的跨服务 E2E 统一位于 [`tests/e2e/`](../../tests/e2e/)。

## 使用顺序

1. 阅读 [`TestEnvironment.md`](./TestEnvironment.md)，确认目标机、端口和基础设施。
2. 按 [`DEPLOY-AND-TEST.md`](./DEPLOY-AND-TEST.md) 或 [`01-runbook.md`](./01-runbook.md) 完成部署。
3. 部署完成后，按 [`tests/e2e/README.md`](../../tests/e2e/README.md) 配置账号并执行指定 case。
4. 遇到异常，参考 [`04-troubleshooting.md`](./04-troubleshooting.md)。

## 文档清单

| 文档 | 用途 |
|------|------|
| `DEPLOY-AND-TEST.md` | 部署和测试环境操作入口 |
| `TEST-PLAN.md` | 验收范围和通过条件 |
| `TestEnvironment.md` | 环境拓扑、端口和账号约定 |
| `01-runbook.md` | 分阶段部署步骤和历史排障记录 |
| `02-test-cases.md` | E2E 保留/删除决策和 case 索引 |
| `03-known-issues.md` | 已知问题 |
| `04-troubleshooting.md` | 故障排查 |
| `scripts/` | 构建、启动和门户应用注册脚本 |

## 部署命令

```bash
cd /mnt/data1/Ruoyu.Study
export IDENTITY_REPO_DIR=/mnt/data1/QuantumZhou.Identity
bash docs/deploy-test/scripts/rebuild-and-test.sh
```

该脚本只重建并启动服务，不运行 E2E，不清空共享数据，也不创建 Docker 网络。E2E 使用已经运行的生产同构测试环境：

```bash
export E2E_BASE_URL=http://192.168.55.10
export E2E_ADMIN_PASSWORD='...'
export E2E_STUDENT_PHONE='...'
export E2E_TEACHER_PHONE='...'
bash tests/e2e/run.sh
```

## 关联入口

| 入口 | 用途 |
|------|------|
| [`PROJECT.md`](../../PROJECT.md) | 服务、端口和仓库结构事实索引 |
| [`docs/env/README.md`](../env/README.md) | 基础设施启动脚本 |
| [`tests/integration/docs/README.md`](../../tests/integration/docs/README.md) | .NET 集成测试基础设施 |
| [`tests/e2e/README.md`](../../tests/e2e/README.md) | 生产同构 E2E case |
