---
alwaysApply: false
description: 当任务涉及文档生成、docs 重构、基于 docs 的功能落地，或基于 bug、需求、日志、告警执行通用变更时使用本规则。
---
# 文档与模板路由

> 共享规则（所有任务自动遵循）：
> - `.agent/rules/docs-structure-policy.md`
> - `.agent/rules/execution-baseline-policy.md`
> - `.agent/rules/human-review-file-policy.md`
> - 涉及后端 (.NET) 时加读 `.agent/rules/dotnet-coding-policy.md`

## 按任务类型路由

| 任务类型 | 先读 prompt | 说明 |
|----------|------------|------|
| 文档生成/整理/重构/dir结构调整 | `doc-generation-prompt.md` | 文档优先，代码为准 |
| 基于 docs 的功能落地/修复/审计整改 | `agent-execution-prompt.md` | 逐功能点闭环 |
| 基于 bug/需求/日志/告警/配置/性能/安全问题 | `general-change-execution-prompt.md` | 输入拆解→根因修复 |
| 代码审查/架构审计/安全审查/质量检查 | `code-review-prompt.md` | 逐维度审查+定级 |
| 补充测试/提升覆盖率/测试重构 | `test-enhancement-prompt.md` | 按优先级覆盖 |

> 模板路径：`.agent/prompts/`，用于补充工作流，不替代 `AGENTS.md`。
> 用户无需复制粘贴 prompt 内容；agent 根据本路由表主动读取对应模板。

## Agent 团队委派

复杂任务优先使用专用 Agent 分工协作（定义见 `AGENTS.md` Agent 团队节）：

| 场景 | 委派给 | 理由 |
|------|--------|------|
| 审查代码变更、架构审计 | `@code-reviewer` | 专职审查，只读隔离 |
| 补充测试、提升覆盖率 | `@test-writer` | 专用测试编写，dotnet test 验证 |
| 同步文档、清理审计文件 | `@doc-maintainer` | 文档维护，低成本 |
| 深度安全审计、密钥扫描 | `@security-auditor` | 安全专用，深度分析 |
| 探索陌生模块、影响面分析 | `@repo-explorer` | 快速搜索，低成本 |

> Agent 定义文件：`.claude/agents/*.md`（Claude Code）/ `.trae/agents/*.md`（Trae）
