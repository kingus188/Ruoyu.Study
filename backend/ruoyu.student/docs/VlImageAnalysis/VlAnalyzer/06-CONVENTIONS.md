# VlAnalyzer — 约定与规范 (CONVENTIONS)

## 命名约定

- **命名空间**：领域代码使用 `Ruoyu.Study.Student.Domain.Services`；Host 层使用 `Ruoyu.Study.Student.Host.Services.VlImageAnalysis`。
- **类名**：分析器实现采用 `VlUploadAnalyzer`；占位实现采用 `PlaceholderUploadAnalyzer`；配置选项采用 `VlAnalyzerOptions`；模型采用 `AnalysisResult`/`ImageGroup`。
- **方法名**：动词开头，遵循 `[动词][名词][Async]`，如 `AnalyzeAsync`、`LoadImagesAsBase64Async`、`CompressImage`、`BuildPrompt`、`BuildRequestBody`、`SendRequestWithRetryAsync`、`ParseResponse`、`TryParseGroups`。
- **私有方法**：采用 PascalCase；纯函数（如 `CompressImage`、`BuildPrompt`）使用 `static`；内部 DTO（如 `VlApiResponse`、`VlChoice`、`VlMessage`、`VlGroupDto`）使用 `private class`。
- **字段**：私有依赖注入字段采用 `_camelCase` 下划线前缀（如 `_ossService`、`_httpClientFactory`、`_options`、`_logger`）；常量采用 PascalCase（如 `MaxImageLongSide`）。
- **配置节**：`VlAnalyzer`，字段采用 PascalCase（与 `VlAnalyzerOptions` 属性一致），JSON 序列化时使用 `snake_case_lower`（通过 `JsonNamingPolicy.SnakeCaseLower`）。

## 日志和安全要求

- **禁止记录敏感信息**：不得在日志中记录 API 密钥、完整图片 Base64 数据、完整 OSS 访问签名；`studentId` 仅在错误上下文中记录，且不得与姓名/手机号等身份信息同时出现。
- **日志级别**：
  - `Debug`：VL API 原始响应内容（仅本地开发启用）。
  - `Information`：重试操作（`Retrying VL analysis`）。
  - `Warning`：API 返回非成功状态码、响应解析失败、空 choices、图片加载失败、无法提取分组 JSON。
  - `Error`：分析整体失败（由 Worker 层记录）。
- **路径安全**：OSS 路径仅在 `InvalidOperationException` 消息中出现，用于排查问题，不记录到 Info 级别日志。
- **错误消息**：对外返回的异常消息不应包含 API 密钥或内部堆栈细节，应提供面向排查的简短描述（如 `"Failed to load image {i} from OSS: {path}"`）。

## 错误消息格式约定

| 场景 | 消息文本 |
| --- | --- |
| 图片路径为空 | 返回 `Skipped=true`，不抛异常 |
| 图片从 OSS 下载失败 | `"Failed to load image {i} from OSS: {path}"` |
| API 4xx 客户端错误 | `"VL API client error ({StatusCode}): {errorContent}"` |
| API 5xx 服务端错误 | `"VL API returned {StatusCode}: {errorContent}"` |
| 所有重试耗尽 | 抛出最后一次异常，或 `"VL analysis failed after retries"` |
| 响应解析失败 | 日志 Warning，返回空 Groups |

> 注：`VlUploadAnalyzer` 内部 `throw` 原始异常时应保留异常类型与消息，由 Worker 层捕获并标记记录为 Failed。

## 测试工具要求

- **框架**：`xUnit` 2.x。
- **Mock**：`Moq` 4.x；外部接口（OSS、HttpClient、Options、Logger）必须通过 Mock 替换，不得在测试中访问真实外部资源。
- **断言风格**：使用 xUnit 内置 `Assert.Equal/NotEqual/True/False/NotNull/Null/Empty/Contains`；避免使用第三方 fluent 断言库以保持项目一致性。
- **异步**：测试方法必须为 `async Task`，使用 `await` 调用被测代码；禁止 `Task.Wait()` / `.Result`。
- **测试命名**：`[被测方法]_[场景]_[预期行为]`，如 `AnalyzeAsync_WhenNoImages_ShouldReturnSkipped`。
- **数据准备**：使用 `SixLabors.ImageSharp` 生成测试图片；Mock `IOssService.DownloadAsync` 返回 `MemoryStream`。
- **确定性**：不依赖时间戳做精确相等断言；GUID 只断言不等于 `Guid.Empty`。

## 代码风格

- 遵循项目现有 C# 风格：`PascalCase` 命名空间、类名、方法名、公共字段；`_camelCase` 私有字段。
- 使用文件顶部的 `using` 指令；不要使用 `this.` 前缀访问成员。
- 构造函数注入依赖的顺序应保持与 DI 容器注册顺序一致。
- 异步方法必须返回 `Task` / `Task<T>`，以 `Async` 后缀结尾。
- JSON 序列化使用 `System.Text.Json`，配置 `PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower`。
- 所有 `IDisposable` 资源（如 `MemoryStream`、`Image`、`HttpResponseMessage`）必须在 `using` 语句中使用。
- 图片压缩使用 `SixLabors.ImageSharp`，`ResizeMode.Max` 保持宽高比，JPEG 质量 85。
- HTTP 客户端通过 `IHttpClientFactory` 创建，不直接 `new HttpClient()`。
- 提示词模板硬编码在 `BuildPrompt` 方法中，使用 `@""` 逐字字符串。

## 代码评审检查清单

- [ ] 方法命名动词准确、语义清晰、无缩写。
- [ ] 外部依赖均通过接口注入，可在测试中替换。
- [ ] API 密钥未记录到日志；日志模板使用结构化参数。
- [ ] 4xx 客户端错误（非 429）不重试；5xx / 429 / 网络异常重试。
- [ ] 重试间隔使用线性退避（`RetryDelayMs * attempt`）。
- [ ] `TryParseGroups` 对索引去重、范围校验、学科/年级回退。
- [ ] 所有 `IDisposable` 资源在 `using` 语句中使用。
- [ ] 测试命名遵循 `[方法]_[场景]_[预期]` 格式，场景覆盖成功、失败、边界、异常。
- [ ] 无编译警告；`dotnet build --configuration Release` 通过。
