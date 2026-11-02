# Ruoyu.Study 平台级文档

> 仓库根目录 `docs/` 存放**跨服务、项目级**的正式文档。
> 各子服务/门户的内部文档位于各自 `<service>/docs/`。

## 目录结构

```
docs/
├── README.md          ← 当前文件（入口）
├── adr/               → 跨上下文架构决策
│   ├── 0001-bounded-context-boundaries.md
│   ├── 0002-homework-identity-authority.md
│   ├── 0003-separate-internal-oss-access-from-public-presigned-routing.md
│   ├── 0004-extract-lexarbor.md
│   ├── 0005-homework-image-promotion-and-reference-ownership.md
│   ├── 0006-homework-annotation-json-authority.md
│   ├── 0007-homework-annotation-current-document.md
│   ├── 0008-signacore-identity-trust-migration.md
│   ├── 0009-doclibrary-structadoc-parse-migration.md
│   ├── 0010-extract-ruoyu-admin.md
│   ├── 0019-vocabulary-learning-context.md
│   ├── 0021-textbook-audio-from-doctheca.md
│   ├── 0022-textbook-listening-records.md
│   └── 0028-student-scoped-ai-tutor-state.md
├── pending-decisions.md → 尚未做出的仓库级决定（仅非空时存在）
├── contexts/          → 上下文术语（跨部署单元或按平台级 ADR 划定的上下文）
│   ├── teaching-staff/
│   │   └── CONTEXT.md
│   └── vocabulary-learning/
│       └── CONTEXT.md
├── env/               → 环境 / 基础设施 / 部署相关
│   ├── README.md
│   └── consul.md      → Consul 服务发现 + 配置中心集成方案
├── deploy-test/       → 远程部署与集成测试文档统一归集处
│   ├── README.md            → 本目录总入口索引
│   ├── DEPLOY-AND-TEST.md   → 远程部署与联调测试执行指南（Agent follow 主文档）
│   ├── TEST-PLAN.md         → 自动测试验收契约
│   ├── TestEnvironment.md   → 测试环境接入手册
│   ├── prompt-run-deploy-test.md → 启动测试的 Agent prompt（可直接 copy）
│   ├── 01-runbook.md        → 实战执行手册（步骤 + 踩坑）
│   ├── 02-test-cases.md     → E2E 保留/删除决策与 case 索引
│   ├── 03-known-issues.md   → 已知问题清单
│   ├── 04-troubleshooting.md → 故障排查指南
│   └── scripts/             → 可执行 bash 脚本
└── overview/          → 项目全局概览（待扩展）
```

> 📌 **集成测试相关文档**已统一归集到 [`deploy-test/`](./deploy-test/README.md) 目录，
> 包括原 `DEPLOY-AND-TEST.md`、`TEST-PLAN.md`、`TestEnvironment.md` 和配套的实战手册/脚本。

## 平台级文档 vs 子项目文档

| 层级 | 路径 | 负责内容 |
|------|------|---------|
| **平台级** | `docs/` | 跨服务决策（ADR）、基础设施约定、全局集成规范 |
| **子项目级** | `<service>/docs/` | 模块内部设计、API 契约、数据模型、单元测试 |

## 领域上下文与决策

| 入口 | 作用 |
|------|------|
| [`CONTEXT-MAP.md`](../CONTEXT-MAP.md) | bounded context、语义关系、Shared Kernel 与适配层索引 |
| [`docs/contexts/`](./contexts/) | 跨部署单元或按平台级 ADR 划定的上下文术语；当前为 Teaching Staff 与 Vocabulary Learning |
| [`docs/adr/`](./adr/) | 跨上下文边界、数据主责和集成模式决策 |
| [ADR-0028：以学生为归属的 AI Tutor 状态](./adr/0028-student-scoped-ai-tutor-state.md) | 已确认目标方案：学生身份、会话与记忆主责；具体接入与验收见其集成设计链接 |
| [`pending-decisions.md`](./pending-decisions.md) | 当前仍需用户或架构取舍的决定；只阻塞声明范围 |
| `<context>/CONTEXT.md` | 单个上下文的领域术语 |
| `<context>/docs/adr/` | 单个上下文内部的架构决策 |

仓库是多上下文模型，不创建根 `CONTEXT.md`。Context 与 ADR 的详细路由见
`.agent/rules/documentation-policy.md`。

## 跨服务引用合同

[StorageReferences](./integrations/StorageReferences.md)定义三引用提供方与外部Admin的v1观察合同、机器校验及启停/恢复边界。

## 子项目文档入口速查

| 子项目 | 文档入口 |
|--------|---------|
| SignaCore（独立仓库） | [github.com/philfanzhou/SignaCore](https://github.com/philfanzhou/SignaCore/blob/main/docs/README.md) |
| Student | `src/services/ruoyu.student/docs/README.md` |
| Mistake | `src/services/ruoyu.mistake/docs/README.md` |
| Homework | `src/services/ruoyu.homework/docs/README.md` |
| Quaestura（已迁出） | [github.com/philfanzhou/Quaestura](https://github.com/philfanzhou/Quaestura/blob/main/docs/README.md) |
| Lexarbor（已迁出） | [github.com/philfanzhou/Lexarbor](https://github.com/philfanzhou/Lexarbor) |
| Doctheca（已迁出） | [github.com/philfanzhou/Doctheca](https://github.com/philfanzhou/Doctheca/blob/main/docs/README.md) |
| Ruoyu.Admin（已迁出） | [github.com/philfanzhou/Ruoyu.Admin](https://github.com/philfanzhou/Ruoyu.Admin/blob/main/docs/README.md) |
| Teacher Portal | `src/teacher_portal/docs/README.md` |
| User Portal | `src/user_portal/docs/README.md` |
| Assistant Portal | `src/assistant_portal/docs/README.md` |

## 仓库级规则索引

| 文件 | 作用 |
|------|------|
| `PROJECT.md` | 仓库结构事实索引 |
| `CONTEXT-MAP.md` | 领域上下文、术语入口和关系索引 |
| `AGENTS.md` | 跨 Agent 核心规则 |
| `.agent/rules/documentation-policy.md` | 文档权威位置与同步条件 |
| `.agent/rules/coding-policy.md` | .NET 与 Vue/TypeScript 编码规范 |
| `.agent/designs/` | 已批准的治理设计 |
| [`tests/documentation/`](../tests/documentation/README.md) | 文档结构、链接与历史基线自动检查 |

## 维护约定

1. 用户可观察行为、公共契约、领域规则、数据、架构、部署和关键验证入口变化时，同步对应权威文档。
2. 不改变行为的内部重构、格式整理和单纯测试补充不强制制造文档变化。
3. 本 `docs/` 目录的变更需在 PR 描述中说明。
4. 跨上下文 ADR 写入 `docs/adr/`，上下文内部 ADR 写入目标上下文的 `docs/adr/`。
5. 现有 `docs/overview/ADR-*.md` 触及时迁移，不进行批量移动。
6. 不创建分散的 `HumanReview.md`；未决设计只进入唯一的 `pending-decisions.md`，决定形成后立即迁出。
