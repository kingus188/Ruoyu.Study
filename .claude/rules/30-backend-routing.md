# 后端 (.NET) 任务路由

## 触发条件

任务涉及 `*.cs`、`*.csproj`、`*.sln`、`Directory.Build.props`、`Directory.Packages.props`、NuGet、TFM、测试项目或 C# 编码规范。

## 执行顺序（必须按此）

1. **先读文档**：进入目标项目的 `docs/README.md`，按目录下钻到影响的模块
2. **先读编码规范**：`.agent/rules/coding-policy.md`
3. **先更新文档**：在改代码前先更新正式文档（问题描述、根因、边界、影响范围、验收方式）
4. **再改代码**：在文档已更新的前提下修改代码
5. **同步回写**：代码变更后回写对应文档，确保文档与代码一致

## 后端编码要点

- 文件作用域命名空间，移除未用 `using`
- 异步方法 `Async` 后缀，避免 `async void`
- 注释/日志/异常消息用**英文**；业务域值可用中文
- 只使用稳定版 NuGet 包，禁止浮动版本
- .NET 8，`<LangVersion>latest</LangVersion>`、`<Nullable>enable</Nullable>`

## 项目特殊规则

| 项目 | 补充规则 |
|------|---------|
| ruoyu.docretrieval | xUnit + Moq + FluentAssertions；Mapster 对象映射；DatabaseInitializer 原生 SQL |
| ruoyu.student | 类名和文件名简短，避免重复模块名前缀；`private` > `internal` > `public` |

## 优先级

- 若代码事实与通用习惯冲突，以项目代码和 `.agent/rules/coding-policy.md` 为准
- 共享规则：`.agent/rules/execution-baseline-policy.md`
