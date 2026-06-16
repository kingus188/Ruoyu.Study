# 文档与模板路由

## 共享规则（所有任务自动遵循）

- `.agent/rules/docs-structure-policy.md` — docs 目录结构、6 件套约定、README 写法
- `.agent/rules/execution-baseline-policy.md` — 执行基线：先读后改、交付要求
- `.agent/rules/human-review-file-policy.md` — HumanReview.md 格式与批复规则

## 按任务类型路由

| 任务类型 | 先读 prompt | 说明 |
|----------|------------|------|
| 文档生成/整理/重构 | `.agent/prompts/doc-generation-prompt.md` | 文档优先，代码为准 |
| 基于 docs 的功能落地/修复 | `.agent/prompts/agent-execution-prompt.md` | 逐功能点闭环 |
| 基于 bug/需求/日志的变更 | `.agent/prompts/general-change-execution-prompt.md` | 输入拆解→根因修复 |
| 代码审查/架构审计 | `.agent/prompts/code-review-prompt.md` | 逐维度审查+定级 |
| 补充测试/提升覆盖率 | `.agent/prompts/test-enhancement-prompt.md` | 按优先级覆盖 |

## Agent 团队委派

| 场景 | 委派给 | 定义文件 |
|------|--------|---------|
| 审查代码变更、架构审计 | `@code-reviewer` | `.claude/agents/code-reviewer.md` |
| 补充测试、提升覆盖率 | `@test-writer` | `.claude/agents/test-writer.md` |
| 同步文档、清理审计文件 | `@doc-maintainer` | `.claude/agents/doc-maintainer.md` |
| 深度安全审计、密钥扫描 | `@security-auditor` | `.claude/agents/security-auditor.md` |
| 探索陌生模块、影响面分析 | `@repo-explorer` | `.claude/agents/repo-explorer.md` |
