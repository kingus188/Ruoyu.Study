# Ruoyu.Study 平台级文档

> 仓库根目录 `docs/` 存放**跨服务、项目级**的正式文档。
> 各子服务/门户的内部文档位于各自 `<service>/docs/`。

## 目录结构

```
docs/
├── README.md          ← 当前文件（入口）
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
│   ├── 02-test-cases.md     → T1-T7 测试用例规格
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

## 子项目文档入口速查

| 子项目 | 文档入口 |
|--------|---------|
| QuantumZhou.Identity | `src/services/QuantumZhou.Identity/docs/README.md` |
| Student | `src/services/ruoyu.student/docs/README.md` |
| Mistake | `src/services/ruoyu.mistake/docs/README.md` |
| Homework | `src/services/ruoyu.homework/docs/README.md` |
| QuestionBank | `src/services/ruoyu.questionBank/docs/README.md` |
| Vocabulary | `src/services/ruoyu.vocabulary/docs/README.md` |
| DocLibrary | `src/services/ruoyu.doclibrary/docs/README.md` |
| Admin Portal | `src/admin_portal/docs/README.md` |
| Teacher Portal | `src/teacher_portal/docs/README.md` |
| User Portal | `src/user_portal/docs/README.md` |
| Assistant Portal | `src/assistant_portal/docs/README.md` |

## 仓库级规则索引

| 文件 | 作用 |
|------|------|
| `PROJECT.md` | 仓库结构事实索引（服务清单、技术栈、端口分配） |
| `AGENTS.md` | Agent 执行规则（文档先行、代码为准） |
| `.claude/rules/` | Claude Code 会话常驻规则 |
| `.agent/rules/` | 共享规则库（编码规范、文档策略、最佳实践） |
| `.agent/prompts/` | 任务模板（文档生成 / 执行 / 审查） |

## 维护约定

1. **行为变化先改文档，后改代码**
2. 本 `docs/` 目录的变更需在 PR 描述中说明
3. 独立 ADR 使用全局统一编号（如 Consul ADR-001），放在 `docs/adr/`（待建）或 `docs/env/`（基础设施类）
