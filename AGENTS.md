# Ruoyu.Study Agent Contract

## 1. Authority

- 用户当前请求优先于仓库默认工作流。
- `AGENTS.md` 是跨 Agent 的仓库级核心规则。
- `PROJECT.md` 是项目清单、职责、依赖、端口和基础设施的权威索引。
- `CONTEXT-MAP.md` 是领域上下文、术语入口和上下文关系的权威索引。
- `.agent/rules/documentation-policy.md` 定义文档落点与同步条件。
- `.agent/rules/coding-policy.md` 定义 .NET 与 Vue/TypeScript 编码约束。
- 不在多个规则文件中复制容易变化的项目清单或技术栈事实。

## 2. Read Before Change

1. 先读 `PROJECT.md`，确认目标项目、职责和依赖。
2. 涉及领域术语、业务边界或架构决策时，读 `CONTEXT-MAP.md` 和目标上下文的 `CONTEXT.md`。
3. 再读目标项目的 `docs/README.md`；若入口缺失，按实际目录定位文档并报告缺口，不得编造入口。
4. 按任务读取相关 overview、module、integration、database、development 或 ADR。
5. 最后读取代码、测试、配置和脚本，再修改文件。

## 3. Truth Model

- 代码、测试、配置和脚本描述当前实现事实（as-is）。
- 已批准的规格和 ADR 描述目标行为或设计决定（to-be）。
- 二者冲突时，先判断是实现未完成、文档过期还是需求变化，不得直接假定任一方正确。
- 不得编造行为、需求、测试结果、完成状态、提交状态或推送状态。

## 4. Documentation Impact

以下变化必须在同一变更中同步权威文档：

- 用户可观察行为；
- 公共 API、事件或集成契约；
- 领域规则或术语；
- 数据结构、迁移或数据主责；
- 架构边界或难以逆转的技术选择；
- 部署、配置、运维或关键验证方式。

以下变化默认不要求创建或修改功能文档：

- 不改变行为的内部重构；
- 格式化、局部重命名和机械整理；
- 只增加已有行为的测试覆盖；
- 修复实现偏离既有规格的问题；
- 不影响外部契约的局部性能优化。

详细规则见 `.agent/rules/documentation-policy.md`。

## 5. Design Workflows

- `grill-with-docs` 适合跨服务设计、术语冲突、多方案取舍和难以逆转的决策；用户可以显式调用，Agent 也可以在任务明显符合这些条件时主动调用，并应说明原因。
- 明确缺陷、机械重构、测试补充和只读审查不强制使用 Grill。
- 使用 Grill 时先从 `CONTEXT-MAP.md` 定位上下文；术语写入目标 `CONTEXT.md`，不得创建仓库根单一 `CONTEXT.md`。
- 跨上下文决策写入 `docs/adr/`，上下文内部决策写入该上下文的 `docs/adr/`。
- 仓库正确性不得依赖个人环境是否安装某个 Skill。

## 6. Pending Decisions

- 不得创建或恢复分散的 `HumanReview.md`。
- 仓库级尚未做出的决定只写入 `docs/pending-decisions.md`。
- 待决事项只阻塞文件中声明的范围，不冻结无关任务。
- 决定形成后迁入 ADR、CONTEXT、能力文档或实施 Issue，并从 pending 文件移除。
- 完成记录、测试结果、普通缺陷和代码卫生建议不得写入 pending 文件。

## 7. Coding

- 涉及 `.cs`、`.csproj`、`.sln` 或 NuGet 时，先读 `.agent/rules/coding-policy.md` 的后端部分。
- 涉及 Vue、TypeScript、JavaScript、CSS 或 Vite 时，先读目标前端的 `frontend/docs/frontend-spec.md` 和 coding policy 的前端部分。
- 沿用现有框架、目录、测试工具和依赖；新增依赖前先确认仓库没有等价能力。
- 行为变化和缺陷修复必须有与风险相称的测试。

## 8. Safety

- 写文件前确认目标路径和作用范围。
- 删除、移动或批量改写前先验证精确目标。
- Before release or deployment work, follow `docs/release-and-deployment.md`. It is the authority for artifact identity, environment scope, dependency order, acceptance and rollback. The full rebuild script is test-only and requires `--environment test`.

## 9. Verification

- 单项目后端：在对应目录运行 `dotnet build <Solution>.sln --configuration Release` 和适用的 `dotnet test`。
- 前端：在目标 `frontend/` 或 `admin_frontend/` 目录运行项目实际定义的构建命令。
- 快速仓库验证：

```bash
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration
```

- 含前端构建：

```bash
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e
```

- 完整验证：

```bash
./tests/integration/scripts/pre-commit.sh
```

- 未运行、失败或无法执行的验证必须如实说明。

## 10. Project Navigation

- 仓库结构和服务通信关系：`PROJECT.md`
- 领域上下文和术语入口：`CONTEXT-MAP.md`
- 跨上下文决策：`docs/adr/`
- 平台级文档入口：`docs/README.md`
- 子项目内部文档入口：`<project>/docs/README.md`
- 集成测试入口：`tests/integration/docs/README.md`
- Agent 配置说明：`.agent/README.md`

## Instructions moved from CLAUDE.md

# Claude Code

- 项目专用 Agent 定义位于 `.claude/agents/`。
- 使用 `/memory` 验证本文件和 `AGENTS.md` 已加载。

## English working environment

Write in English: project-maintained documentation (README and docs), Issue and Change Request titles and bodies, Comments, Discussions, Review Threads, and future commit messages, unless a maintainer explicitly requests another language. Preserve historical Issues, Change Requests, and comments. Do not translate code, commands, paths, identifiers, logs, technical data, or quoted external text. Preserve other project conventions.
