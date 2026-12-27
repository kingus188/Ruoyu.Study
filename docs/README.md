# Ruoyu.Study Platform Documentation

> The repository root `docs/` directory holds formal **cross-service, project-level** documentation.
> Internal documentation for each service/portal lives in its own `<service>/docs/`.

[Vocabulary roster API benchmark](overview/vocabulary-roster-benchmark.md)

## Agent access and exam analysis

- [Current Ruoyu MCP access](../src/user_portal/docs/Integration/Mcp.md) and [exam archive](../src/user_portal/docs/modules/ExamArchive.md)
- [ADR-0052 · Public gateway with domain-owned providers](adr/0052-mcp-provider-gateway.md)
- [Target design for Skills over MCP, reports and PDF export](integrations/exam-analysis.md) · [Phased implementation plan](../.agent/plans/exam-analysis.md)

## Paper-based mistake re-practice

- [Agreed product specification](integrations/mistake-repractice/spec.md)
- [Cross-repository implementation and verification](integrations/mistake-repractice/design.md)
- [ADR-0046 · Ownership and integration boundaries](adr/0046-mistake-repractice.md)

## Directory Structure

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
│   ├── 0029-student-scoped-ai-tutor-state.md
│   ├── 0030-portal-hosted-administration.md
│   ├── 0031-retire-mistake-to-emenda.md
│   └── 0035-extract-exercita.md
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

> 📌 **Integration-test documentation** is now collected in the [`deploy-test/`](./deploy-test/README.md) directory,
> including the former `DEPLOY-AND-TEST.md`, `TEST-PLAN.md`, `TestEnvironment.md` and the accompanying hands-on runbooks/scripts.

## Platform Documentation vs Subproject Documentation

| Level | Path | Responsible for |
|------|------|---------|
| **Platform** | `docs/` | Cross-service decisions (ADRs), infrastructure conventions, global integration specifications |
| **Subproject** | `<service>/docs/` | Internal module design, API contracts, data models, unit tests |

## Domain Contexts and Decisions

| Entry | Purpose |
|------|------|
| [`CONTEXT-MAP.md`](../CONTEXT-MAP.md) | Index of bounded contexts, semantic relationships, the Shared Kernel and adapter layers |
| [`docs/contexts/`](./contexts/) | Terminology for contexts that span deployment units or are defined by a platform-level ADR; currently Teaching Staff and Vocabulary Learning |
| [`docs/adr/`](./adr/) | Decisions on cross-context boundaries, data ownership and integration patterns |
| [ADR-0037: Extract Studia](./adr/0037-extract-studia.md) | Learner service ownership, deployment and Portal integration |
| [ADR 0051 Studia-managed tutoring](./adr/0051-studia-tutoring.md) | Conversation ownership and replaceable answer agents |
| [ADR-0043 Learning analysis archive](./adr/0043-learning-analysis-archive.md) | Report ownership and portal integration |
| [ADR-0044 Assign analysis exercises](./adr/0044-assign-analysis-exercises.md) | Versioned exercise links to ordinary homework |
| [ADR-0045 Prevent duplicate worksheet and exam pages](./adr/0045-exact-page-deduplication.md) | Upload checks, archive ownership and indexed lookup |
| [ADR-0050 Daily vocabulary progress](./adr/0050-daily-practice-count.md) | One word per daily answer and a fixed repetition count |
| [ADR-0049 Portal MCP](./adr/0049-portal-mcp.md) | Single Ruoyu tool catalog and provider authorization |
| [ADR-0029: Student-scoped AI Tutor state](./adr/0029-student-scoped-ai-tutor-state.md) | Approved student identity, conversation and memory ownership; integration and acceptance details are linked from the ADR |
| [ADR-0030: Portal-hosted administration](./adr/0030-portal-hosted-administration.md) | Accepted: each Portal hosts its own SignaCore-admin console; Ruoyu.Admin and Storage Audit are retired step by step |
| [ADR-0031: Retire the in-repo Mistake service for the external Emenda product](./adr/0031-retire-mistake-to-emenda.md) | Accepted: the mistake service is deployed from the external repository Emenda (v0.1.1-rc.2, API-key caller auth); Mistake Learning is maintained there, the Portals' BFF contracts are unchanged |
| [ADR-0035: Extract Homework into Exercita](./adr/0035-extract-exercita.md) | Homework provider and deployment ownership |
| [ADR-0036: Shared student originals](./adr/0036-shared-student-originals.md) | Image ownership, independent business references and retention boundaries |
| [`pending-decisions.md`](./pending-decisions.md) | Decisions that still need a user or architecture trade-off; they block only their declared scope |
| `<context>/CONTEXT.md` | Domain terminology for a single context |
| `<context>/docs/adr/` | Architecture decisions internal to a single context |

The repository uses a multi-context model and does not create a root `CONTEXT.md`. For detailed Context and ADR routing, see
`.agent/rules/documentation-policy.md`.

## Cross-Service Reference Contract

StorageReferences v1, the reference observation contract for the retired Storage Audit, was removed by ADR-0030 step 4.

## Subproject Documentation Entry Quick Reference

| Subproject | Documentation entry |
|--------|---------|
| SignaCore (separate repository) | [github.com/philfanzhou/SignaCore](https://github.com/philfanzhou/SignaCore/blob/main/docs/README.md) |
| Student | [Studia documentation](https://github.com/philfanzhou/Studia/tree/main/docs) |
| Emenda (moved out, formerly Mistake) | [github.com/philfanzhou/Emenda](https://github.com/philfanzhou/Emenda) |
| Homework (Exercita) | [Exercita documentation](https://github.com/philfanzhou/Exercita/blob/main/docs/README.md) |
| Quaestura (moved out) | [github.com/philfanzhou/Quaestura](https://github.com/philfanzhou/Quaestura/blob/main/docs/README.md) |
| Lexarbor (moved out) | [github.com/philfanzhou/Lexarbor](https://github.com/philfanzhou/Lexarbor) |
| Doctheca (moved out) | [github.com/philfanzhou/Doctheca](https://github.com/philfanzhou/Doctheca/blob/main/docs/README.md) |
| Ruoyu.Admin (moved out, retired by ADR-0030) | [github.com/philfanzhou/Ruoyu.Admin](https://github.com/philfanzhou/Ruoyu.Admin/blob/main/docs/README.md) |
| Teacher Portal | `src/teacher_portal/docs/README.md` |
| User Portal | `src/user_portal/docs/README.md` |

## Repository Rule Index

| File | Purpose |
|------|------|
| [Capacity checks](./capacity.md) | PostgreSQL pool budgets and single-node SeaweedFS compaction |
| [`release-and-deployment.md`](./release-and-deployment.md) | Release identity, deployment scope, dependency order, acceptance, rollback and current enforcement limits |
| `PROJECT.md` | Index of repository structure facts |
| `CONTEXT-MAP.md` | Index of domain contexts, terminology entries and relationships |
| `AGENTS.md` | Core cross-Agent rules |
| `.agent/rules/documentation-policy.md` | Authoritative documentation locations and synchronization conditions |
| `.agent/rules/coding-policy.md` | .NET and Vue/TypeScript coding standards |
| `.agent/designs/` | Approved governance designs |
| [`tests/documentation/`](../tests/documentation/README.md) | Automatic checks for documentation structure, links and the historical baseline |

## Maintenance Conventions

1. When user-observable behavior, public contracts, domain rules, data, architecture, deployment or key verification entry points change, update the corresponding authoritative documentation.
2. Internal refactoring that does not change behavior, formatting cleanups and test-only additions do not require documentation changes.
3. Changes to this `docs/` directory must be described in the PR description.
4. Cross-context ADRs go in `docs/adr/`; ADRs internal to a context go in that context's `docs/adr/`.
5. Existing `docs/overview/ADR-*.md` files are migrated when touched; they are not moved in bulk.
6. Do not create scattered `HumanReview.md` files; undecided designs go only into the single `pending-decisions.md` and move out as soon as a decision is made.
