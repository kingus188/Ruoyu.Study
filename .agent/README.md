# .agent 目录说明

- `prompts/`：按任务类型拆分的工作流参考模板（agent 自动按路由读取，用户无需复制粘贴）
  - `doc-generation-prompt.md` — 文档生成/整理/重构
  - `agent-execution-prompt.md` — 基于 docs 的功能落地/修复/审计
  - `general-change-execution-prompt.md` — 基于 bug/需求/日志的通用变更
  - `code-review-prompt.md` — 代码审查/架构审计/安全审查
  - `test-enhancement-prompt.md` — 测试补充/覆盖率提升
- `rules/`：共享规则
  - `docs-structure-policy.md` — 仓库级共享 docs 结构规则
  - `execution-baseline-policy.md` — 跨场景执行基线
  - `human-review-file-policy.md` — 人工审核文件规则
  - `dotnet-coding-policy.md` — .NET 编码规范
- `skills/`：agent 技能素材（预留）
- 运行时路由规则：`.claude/rules/10-docs-routing.md`、`.claude/rules/30-backend-routing.md`、`.claude/rules/40-frontend-routing.md`、`.trae/rules/10-docs-routing.md`、`.trae/rules/30-backend-routing.md`、`.trae/rules/40-frontend-routing.md`
