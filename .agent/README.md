# Agent Configuration

`AGENTS.md` 是跨 Agent 核心规则的唯一权威入口。

## Shared policies

- `rules/documentation-policy.md`：文档权威位置、同步条件和过渡规则。
- `rules/coding-policy.md`：.NET 与 Vue/TypeScript 编码规范。

## Design records

- `designs/`：已批准的 Agent 与仓库治理设计。
- `plans/`：待执行的阶段性计划；执行完成后按计划清理。

## Runtime adapters

- Claude Code：根目录 `CLAUDE.md` 导入 `AGENTS.md`。
- Trae：`.trae/rules/00-baseline.md` 指向 `AGENTS.md`。
- Codex：直接读取 `AGENTS.md`。

通用设计、调试、测试、审查和验证工作流由用户指令与当前环境可用 Skill 提供，不在本目录维护重复 Prompt。
