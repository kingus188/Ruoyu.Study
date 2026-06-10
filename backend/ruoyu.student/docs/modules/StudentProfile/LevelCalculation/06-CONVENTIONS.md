# LevelCalculation — 约定与规范 (CONVENTIONS)

> **实现状态**：以下约定为等级计算功能实现时需遵循的规范。当前仅 `Level` 枚举已实现，领域服务方法待实现。

## 命名约定

- **命名空间**：领域代码使用 `Ruoyu.Study.Student.Domain.*`。
- **类名**：领域服务采用 `XxxDomainService`；枚举使用 PascalCase（如 `Level`）。
- **方法名**：动词开头，如 `CalculateLevel`（纯函数无需 `Async` 后缀）。
- **枚举值**：PascalCase，从 1 开始（0 保留为未指定），如 `Level.Low = 1`、`Level.Medium = 2`、`Level.High = 3`。

## 日志和安全要求

- **无需日志**：等级计算为纯函数，无 IO 操作，无需记录日志。
- **无安全风险**：纯计算逻辑，不涉及敏感数据或外部访问。

## 错误消息格式约定

- 等级计算方法不抛出异常，输入校验由调用方负责。
- 若调用方需要处理非法输入（如负数分数），应在 gRPC 层校验并返回 `InvalidArgument` 错误。

## 测试工具要求

- **框架**：`xUnit` 2.x。
- **Mock**：无需 Mock（纯函数，无外部依赖）。
- **断言风格**：使用 xUnit 内置 `Assert.Equal`。
- **测试命名**：`[被测方法]_[场景]_[预期行为]`，如 `CalculateLevel_ScoreBelow90_ShouldReturnLow`。
- **边界值覆盖**：89/90/119/120 为关键边界值，必须覆盖。

## 代码风格

- 遵循项目现有 C# 风格：`PascalCase` 命名空间、类名、方法名、枚举值。
- 纯函数使用 `static` 修饰（若不依赖实例状态）。
- 条件判断使用简单的 `if/else` 链，不使用 `switch` 表达式（逻辑简单，可读性优先）。
- 禁止在计算方法中引入任何 IO 操作或外部依赖。
