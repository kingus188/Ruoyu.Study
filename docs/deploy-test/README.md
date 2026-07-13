# 远程部署联调测试实战手册

> 本目录收录 Ruoyu.Study **所有**远程部署与集成测试相关的文档和脚本。
> 目标：**代码大幅改动后，Agent 或人类运维照着这套文档+脚本就能复现一次等价的完整测试**。
>
> 本目录是原散落在 `docs/` 下的测试文档的统一归集处（2026-07-12 整理）。

---

## 何时使用本目录

- 代码涉及多服务/BFF 联动改动后，需要回归验证整套部署
- 微服务迁移（如 gRPC→HTTP）、端口调整、配置键名变更后
- 新机器初始化部署、镜像重建后的冒烟
- 定期回归（建议每月或重大 release 前跑一次）

## 文档清单

| 文档 | 类型 | 用途 |
|------|------|------|
| **[DEPLOY-AND-TEST.md](./DEPLOY-AND-TEST.md)** | 入口指南 | 远程部署与联调测试执行指南（Agent follow 的主文档） |
| **[TEST-PLAN.md](./TEST-PLAN.md)** | 验收契约 | 自动测试验收契约（测试范围、通过条件、SSH 接入实战经验） |
| **[TestEnvironment.md](./TestEnvironment.md)** | 环境手册 | 测试环境接入手册（环境拓扑、登录权限、端口分配） |
| **[01-runbook.md](./01-runbook.md)** | 实战手册 | 按阶段顺序的操作步骤 + 踩坑警告（N1-N6） |
| **[02-test-cases.md](./02-test-cases.md)** | 用例规格 | T1-T7 测试用例规格（请求/响应/断言） |
| **[03-known-issues.md](./03-known-issues.md)** | 问题清单 | 已知问题清单（含修复状态：✅ 已修复 / ⏳ 待修复） |
| **[04-troubleshooting.md](./04-troubleshooting.md)** | 故障排查 | 现象 → 根因 → 修复命令（8 大类问题） |
| **[prompt-run-deploy-test.md](./prompt-run-deploy-test.md)** | Agent Prompt | 启动测试的 prompt，可直接 copy 给 Agent 执行 |

## 脚本清单

| 脚本 | 作用 |
|------|------|
| [scripts/rebuild-and-test.sh](./scripts/rebuild-and-test.sh) | **一键重建镜像+启动+测试**（推荐，含 doc-converter） |
| [scripts/run-all-tests.sh](./scripts/run-all-tests.sh) | 主测试脚本：健康检查 + T1-T10（含 doc-converter 健康检查） |

> 所有服务在启动时会通过 `DatabaseInitializer` 自动建表/迁移，无需额外的初始化脚本（已删除 `init-db-tables.sh`）。

脚本详细说明见 [scripts/README.md](./scripts/README.md)。

## 目录结构

```
docs/deploy-test/
├── README.md                 ← 本文件（总入口）
├── DEPLOY-AND-TEST.md        ← 远程部署与联调测试执行指南（入口指南）
├── TEST-PLAN.md              ← 自动测试验收契约
├── TestEnvironment.md        ← 测试环境接入手册
├── prompt-run-deploy-test.md ← 启动测试的 Agent prompt（可直接 copy）
├── 01-runbook.md             ← 实战执行手册（步骤 + 踩坑）
├── 02-test-cases.md          ← T1-T7 测试用例规格
├── 03-known-issues.md        ← 已知问题清单（含修复状态）
├── 04-troubleshooting.md     ← 故障排查指南
└── scripts/                  ← 可执行 bash 脚本（在远程机上执行）
    ├── README.md             ← 脚本说明与执行顺序
    ├── rebuild-and-test.sh   ← 一键重建镜像+启动+测试（推荐）
    └── run-all-tests.sh      ← 主测试脚本：健康检查 + T1-T7
```

## 快速开始

**前置条件**：已 SSH 连接到目标机器，代码已就位于 `/mnt/data1/Ruoyu.Study`，基础设施（PostgreSQL/Consul/OpenSearch/SeaweedFS）已启动。

**硬性要求：每次测试都必须重建所有镜像。** 使用一键脚本：

```bash
ssh ruoyutester@<VM>
cd /mnt/data1/Ruoyu.Study
bash docs/deploy-test/scripts/rebuild-and-test.sh
```

脚本会自动完成：环境检查 → 停业务容器 → 调用 `00-all.build.sh` 重建镜像 → 调用各 `start.sh` 启动服务（服务自带建表逻辑）→ 跑 T1-T7 测试 → 生成报告到 `/mnt/data1/deployment-report.md`。

**单步执行**（调试用）见 [scripts/README.md](./scripts/README.md#单步执行调试用)。

**让 Agent 执行**：直接 copy [prompt-run-deploy-test.md](./prompt-run-deploy-test.md) 的内容给 Agent。

## 测试覆盖范围

| 维度 | 覆盖点 |
|------|--------|
| 基础设施 | PostgreSQL / SeaweedFS / OpenSearch / Consul |
| 基础服务 | doc-converter (FastAPI + LibreOffice) / Consul KV FileConversion 配置注入 |
| 认证 | Identity 密码登录 + SMS 旁路码登录（admin/学生/教师） |
| 认证深度 | T8: Refresh Token 轮换 + 旧 token 失效验证 |
| BFF 链路 | Admin Portal → Identity / Student / Mistake |
| BFF 深度 | T9: 学生列表分页 + 年级枚举（BFF 代理结构验证） |
| 前端可达性 | User / Teacher / Assistant Portal Web + Admin Portal |
| 微服务冒烟 | Student / Mistake / Homework / QuestionBank / Vocabulary / DocLibrary |
| 对象存储 | SeaweedFS S3 端口可达性 |
| 搜索后端 | OpenSearch 集群健康 + T10: 索引列表 |
| UT 盲区覆盖 | T8/T9/T10 针对无 UT 的 RefreshTokenService / BFF 代理 / DocLibrary 流水线 / doc-converter 做集成测试 |

## 测试账号

| 角色 | 登录方式 | 标识 | 凭证 |
|------|---------|------|------|
| 管理员 | 用户名密码 | `admin` | `Qwer1234`（Identity bootstrap） |
| 学生 | 手机验证码 | `13800001111` | 旁路码 `666666` |
| 教师 | 手机验证码 | `13800002222` | 旁路码 `666666` |

> ⚠️ 旁路码 `666666` 由 `Sms__BypassCode` 环境变量配置，生产环境**必须**关闭此旁路。

## 关键约定

1. **不修改 repo 代码** — 所有修复都用运行时环境变量或手动 SQL（部分 start.sh bug 已在本轮修复）
2. **不执行 `git commit` / `git push`** — 仅 `git pull` 更新代码
3. **SSH 凭据不写入文件** — 由调用方临时提供
4. **所有数据落 `/mnt/data1`** — 报告也写到 `/mnt/data1/deployment-report.md`
5. **遇到阻塞先停下问用户** — 不要在错误路径上反复重试

## 本次执行基线（2026-07-12）

- 18 个容器全部 Running
- T1/T2/T3/T6/T7 全部 PASS
- T4/T5 PARTIAL（服务存活，端到端业务流程待补测）
- N1/N2/N3/N5/N6 全部已代码修复，重建镜像即可验证
- 详见 [01-runbook.md 第 7 节：本次执行结果](./01-runbook.md#7-本次执行结果2026-07-12)

## 关联文档（不在本目录）

| 文档 | 位置 | 用途 |
|------|------|------|
| 基础设施容器清单 | [`docs/env/README.md`](../env/README.md) | PostgreSQL/SeaweedFS/OpenSearch/Consul 启动脚本 |
| Consul 接入细节 | [`docs/env/consul.md`](../env/consul.md) | Consul 服务发现 + 配置中心集成方案 |
| 项目事实索引 | [`PROJECT.md`](../../PROJECT.md) | 仓库级项目结构、服务清单、端口分配 |
| 集成测试指南 | [`tests/integration/docs/README.md`](../../tests/integration/docs/README.md) | E2E 测试环境管理脚本说明 |
