# Ruoyu.Study Agent 规则

## 适用范围
- 本文件是仓库级常驻规则，适用于在本仓库工作的 agent。
- 修改代码或文档前，先阅读最近的项目文档入口。
- 子项目 docs 用来定位任务，代码、测试、配置、脚本是最终事实源。

## 核心规则
- 以代码为准，不得编造行为、需求、测试结果或完成状态。
- 先读 docs，再读代码，再修改文件。
- 代码和正式文档必须同步；行为变化后必须回写对应文档。
- 优先复用现有结构，不新增大而全的总括文档。
- 遇到小范围不确定时先深查再继续，不要轻易中断。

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
- 文档生成、基于 docs 的实现执行、基于 bug/需求/日志的通用变更任务，先读 `.agent/rules/execution-baseline-policy.md`。
- 文档生成、基于 docs 的实现执行、基于 bug/需求/日志的通用变更任务，先读 `.agent/rules/human-review-file-policy.md`。
- 文档生成、文档整理、docs 重构任务，先读 `.agent/prompts/doc-generation-prompt.md`。
- 基于 docs 执行实现、修复、审计闭环任务，先读 `.agent/prompts/agent-execution-prompt.md`。
- 基于 bug、需求、日志、告警的通用变更任务，先读 `.agent/prompts/general-change-execution-prompt.md`。
- 涉及 `.cs`、`.csproj`、`.sln`、NuGet、TFM、测试项目或 .NET 编码规范时，先读 `.agent/rules/dotnet-coding-policy.md`。

## Agent 资产
- `.agent/prompts/` 下的文件用于复杂或专项任务模板。
- `.agent/rules/docs-structure-policy.md` 是仓库级共享 docs 结构规则事实源。
- `.agent/rules/execution-baseline-policy.md` 是跨场景执行基线。
- `.agent/rules/human-review-file-policy.md` 是唯一人工审核文件规则事实源。
- `.agent/rules/dotnet-coding-policy.md` 是仓库级共享 .NET 编码规范唯一事实源。
- 运行时规则分别放在 `.claude/rules/` 和 `.trae/rules/`。
- 这些模板不是常驻规则主入口，本文件才是共享基线。
