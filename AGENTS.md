# 仓库 Agent 规则

## 适用范围
- 本文件是仓库级常驻规则，适用于在本仓库工作的 agent。
- 修改代码或文档前，先阅读最近的项目文档入口。
- 子项目 docs 用来定位任务，代码、测试、配置、脚本是最终事实源。

## 核心规则
- 以代码为准，不得编造行为、需求、测试结果或完成状态。
- 首次进入仓库时，先读 `PROJECT.md` 了解项目结构与子项目关系，再按任务进入对应子项目。
- 先读 docs，再读代码，再修改文件。
- 代码和正式文档必须同步；行为变化后必须回写对应文档。
- 优先复用现有结构，不新增大而全的总括文档。
- 遇到小范围不确定时先深查再继续，不要轻易中断。
- **目录结构事实**：后端微服务在 `src/services/` 下（如 `src/services/ruoyu.student/`），门户项目在 `src/` 下（如 `src/teacher_portal/`）。**禁止使用 `backend/` 作为项目路径前缀**——该目录已不存在。写文件前必须先确认目标路径实际存在。

## 文档规则
- 从各项目的 `docs/README.md` 进入，并按既有阅读顺序下钻。
- 涉及 docs 目录结构、README 导航、文档迁移或 docs 重构时，先读 `.agent/rules/docs-structure-policy.md`。
- 项目内 `docs/` 用于承载项目正式文档事实；agent 专属规则与提示词不进入项目 `docs/`。
- 根目录文档保持薄；详细内容下沉到 `overview/`、`modules/`、`Integration/`、`database/`、`development/`。
- 每类事实只保留一个权威位置，例如数据库事实只放在 `database/`。
- 只使用真实文件路径和有效相对链接。

## 审计规则
- 统一遵循 `.agent/rules/human-review-file-policy.md`。
- 各项目 `docs/` 下最终只保留一个人工审核文件：`docs/HumanReview.md`。
- 已解决项必须在本轮内移除；若已无遗留问题，直接删除 `docs/HumanReview.md`。
- 不要在最终人工审核文件中保留已完成事项、已通过检查、历史整改说明或过程性记录。
- **批复为空 = 尚未审查，禁止擅自修改代码**。只有人工批复"同意修复"或给出具体修复指示的项，才能动手改代码。

## 执行规则
- 能修复的问题直接修复，不只停留在报告层。
- 对行为变化、缺陷修复、校验变化和重要边界情况补充或更新聚焦测试。
- 真实执行验证命令；未运行或失败的测试、验证、推送不得写成成功。
- 不得回退无关的用户改动。

## 安全规则
- 不得伪造完成状态、验证结果或推送结果。
- 仍需人工处理的问题不得漏记。
- 不得破坏现有 docs 的目录职责。

## 任务路由

> 共享规则（所有场景自动遵循）：
> - `.agent/rules/execution-baseline-policy.md` — 执行基线
> - `.agent/rules/human-review-file-policy.md` — 人工审核文件规则
> - `.agent/rules/docs-structure-policy.md` — docs 结构规则
> - `.agent/rules/docs-first-policy.md` — 文档先行规则（改代码前必须先改文档）

### 按任务类型

| 任务类型 | 参照模板 |
|----------|----------|
| 文档生成/整理/重构/dir结构调整 | `.agent/prompts/doc-generation-prompt.md` |
| 基于 docs 的功能落地/修复/审计整改 | `.agent/prompts/agent-execution-prompt.md` |
| 基于 bug/需求/日志/告警/配置/性能/安全问题 | `.agent/prompts/general-change-execution-prompt.md` |
| 代码审查/架构审计/安全审查/质量检查 | `.agent/prompts/code-review-prompt.md` |
| 补充测试/提升覆盖率/测试重构 | `.agent/prompts/test-enhancement-prompt.md` |
| 涉及后端 (.NET) 代码时 | 加读 `.agent/rules/coding-policy.md`，自动遵循 `30-backend-routing.md` |
| 涉及前端代码时 | 读目标项目的 `frontend/docs/frontend-spec.md`，自动遵循 `40-frontend-routing.md` |

> 运行时路由规则（IDE 自动按条件加载，内容主体均在 `.agent/rules/`）：
> - `10-docs-routing.md` — 文档与模板路由
> - `30-backend-routing.md` — 后端 (.NET) 任务路由
> - `40-frontend-routing.md` — 前端任务路由
>
> `.claude/rules/` 和 `.trae/rules/` 的 `00-baseline.md` 内联所有 alwaysApply 规则（基线+文档先行+审计生命周期），确保每次会话完整加载。
> 其余条件加载规则仍为引用格式，指向 `.agent/rules/` 中的内容主体。

> 用户无需复制粘贴模板内容；agent 根据本路由表在匹配场景下主动读取对应模板。
> 模板用于补充工作流，不替代本 AGENTS.md 共享基线。

## Agent 团队

本项目配置了 5 个专用 Agent，各司其职。主会话根据任务自动委派，用户也可显式调用（如 `@code-reviewer`）。

| Agent | 职责 | 工具 | 模型 | 权限 |
|-------|------|------|------|------|
| `code-reviewer` | 代码审查、架构审计、质量检查 | Read, Glob, Grep, Bash | inherit | 只读 |
| `test-writer` | 补充测试、提升覆盖率 | Read, Write, Edit, Bash, Glob, Grep | inherit | 可写 |
| `doc-maintainer` | 同步文档、清理审计文件 | Read, Write, Edit, Glob, Grep, Bash | inherit | 可写 |
| `security-auditor` | 深度安全审查、密钥扫描 | Read, Glob, Grep, Bash | inherit | 只读 |
| `repo-explorer` | 探索陌生模块、影响面分析 | Read, Glob, Grep | inherit | 只读 |

> 模型设为 `inherit`：子 Agent 跟随主会话的当前模型。若后续需要分级（如轻度任务用轻量模型、重度用高配模型），可改为具体模型 ID。

### 典型协作流程

```
任务："修复 bug + 审查 + 补测试 + 同步文档"

@repo-explorer  → 定位相关代码和影响面
@code-reviewer  → 审查变更（只读报告）
@test-writer    → 补充 UT（dotnet test 通过）
@doc-maintainer → 同步 docs，清理 HumanReview
```

### Agent 定义位置

- Claude Code: `.claude/agents/*.md`
- Trae: `.trae/agents/*.md`
- 两个目录内容相同，提交 Git 团队共享

### 其他 Agent 资源

- `.agent/skills/`：agent 技能素材（预留）
- `.agent/README.md`：`.agent` 目录总览
