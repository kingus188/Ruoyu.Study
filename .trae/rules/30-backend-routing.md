---
alwaysApply: false
globs: **/*.cs,**/*.csproj,**/*.sln,**/Directory.Build.props,**/Directory.Packages.props
---
# 后端 (.NET) 任务路由

## 触发条件

任务涉及 `*.cs`、`*.csproj`、`*.sln`、`Directory.Build.props`、`Directory.Packages.props`、NuGet、TFM、测试项目或 C# 编码规范。

## 执行顺序（必须按此）

1. **先读文档**：进入目标项目的 `docs/README.md`，按目录下钻到影响的模块
2. **先读编码规范**：`.agent/rules/dotnet-coding-policy.md`
3. **先更新文档**：参照 `.agent/prompts/general-change-execution-prompt.md` 的"文档先行"原则 —
   在改代码前先更新正式文档（问题描述、根因、边界、影响范围、验收方式），再实施代码变更
4. **再改代码**：在文档已更新的前提下修改代码
5. **同步回写**：代码变更后回写对应文档，确保文档与代码一致

## 优先级

- 若代码事实与通用习惯冲突，以项目代码和 `dotnet-coding-policy.md` 为准
- 共享规则（所有后端任务自动遵循）：`.agent/rules/execution-baseline-policy.md`
