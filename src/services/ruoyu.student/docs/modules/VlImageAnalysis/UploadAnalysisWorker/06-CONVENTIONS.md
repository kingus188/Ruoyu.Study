# UploadAnalysisWorker — 约定与规范 (CONVENTIONS)

## 命名约定

- **命名空间**：Host 层使用 `Ruoyu.Study.Student.Host.Services.VlImageAnalysis`；领域代码使用 `Ruoyu.Study.Student.Domain.Services`。
- **类名**：Worker 采用 `UploadAnalysisWorker`；队列接口采用 `IUploadAnalysisQueue`；队列实现采用 `UploadAnalysisQueue`。
- **方法名**：动词开头，遵循 `[动词][名词][Async]`，如 `ExecuteAsync`、`RecoverPendingRecordsAsync`、`ProcessRecordAsync`、`MarkUnderReviewAsync`、`MarkFailedAsync`。
- **私有方法**：采用 PascalCase；辅助方法（如 `MarkUnderReviewAsync`）使用 `Async` 后缀。
- **字段**：私有依赖注入字段采用 `_camelCase` 下划线前缀（如 `_serviceProvider`、`_queue`、`_logger`、`_vlOptions`）。
- **配置节**：`VlAnalyzer`，与 VlAnalyzerOptions 属性一致。

## 日志和安全要求

- **禁止记录敏感信息**：不得在日志中记录 VL API 密钥、完整图片数据；`studentId` 仅在错误上下文中记录，且不得与姓名/手机号等身份信息同时出现。
- **日志级别**：
  - `Debug`：乐观并发冲突跳过（`Stale record was already updated`）、记录状态非 Pending 跳过、标记 Processing/UnderReview/Failed 时的并发重试。
  - `Information`：Worker 启动/停止、记录标记 Processing、分析完成、错题创建成功、VL 未配置跳过、重试操作。
  - `Warning`：记录不存在、VL 分析跳过、VL 分析无分组、Mistake 提交失败（业务层面）、标记 UnderReview/Failed 重试。
  - `Error`：分析过程异常、Mistake 提交异常（系统层面）、启动恢复失败、外层未捕获异常（"[Worker] UNCAUGHT"）。
- **结构化日志**：使用 `RecordId`、`Status`、`Attempt`、`Count` 等参数名，如 `_logger.LogError(ex, "Failed to analyze upload record {RecordId}", recordId)`。
- **错误消息**：对外返回的异常消息不应包含内部堆栈细节。

## 错误消息格式约定

| 场景 | 日志消息模板 |
| --- | --- |
| 记录不存在 | `"Upload record {RecordId} not found, skipping"` |
| 记录状态非 Pending | `"Upload record {RecordId} status is {Status}, skipping"` |
| 无图片 | `"Upload record {RecordId} has no images, marking as UnderReview"` |
| 标记 Processing | `"Marked {RecordId} as Processing"` |
| VL 未配置 | `"Upload record {RecordId} VL not configured, marking as UnderReview for admin manual handling"` |
| 分析跳过 | `"Upload record {RecordId} VL analysis skipped, marking as UnderReview for admin manual handling"` |
| 分析无分组 | `"Upload record {RecordId} VL analysis returned no groups, marking as UnderReview for admin manual handling"` |
| 错题创建成功 | `"Upload record {RecordId}: Group {GroupIdx} created mistake item(s): {ItemIds}"` |
| 错题创建失败（业务） | `"Upload record {RecordId}: Group {GroupIdx} failed to create mistake: {Error}"` |
| 错题提交异常（系统） | `"Upload record {RecordId}: Group {GroupIdx} threw exception during SubmitMistakeUpload"` |
| 分析完成汇总 | `"Upload record {RecordId}: Analysis complete. Created {CreatedCount}/{TotalGroups} mistake items."` |
| 分析异常 | `"Failed to analyze upload record {RecordId}"` |
| 外层未捕获 | `"[Worker] UNCAUGHT in ProcessRecordAsync for {RecordId}"` |
| 启动恢复失败 | `"Failed to recover pending records during startup"` |
| Worker 启动 | `"Upload analysis worker started with VL model: {Model}"` 或 `"VL analyzer is not configured (no API key). Worker will mark records as UnderReview for admin manual handling."` |
| Worker 停止 | `"Upload analysis worker stopped"` |

## 测试工具要求

- **框架**：`xUnit` 2.x。
- **Mock**：`Moq` 4.x；外部接口（Analyzer、MistakeSubmitter、Logger、Options）必须通过 Mock 替换，不得在测试中访问真实外部资源。
- **断言风格**：使用 xUnit 内置 `Assert.Equal/NotEqual/True/False/NotNull/Null/Empty/Contains`；避免使用第三方 fluent 断言库以保持项目一致性。
- **异步**：测试方法必须为 `async Task`，使用 `await` 调用被测代码；禁止 `Task.Wait()` / `.Result`。
- **测试命名**：`[被测方法]_[场景]_[预期行为]`，如 `ProcessRecord_WhenAnalyzerSkips_ShouldMarkUnderReview`。
- **数据准备**：使用测试基类 `TestBase` 提供的字段（`_imageUploadRecordRepository`、`_unitOfWork`、`_uploadAnalysisQueue`）；通过 `SeedRecordAsync` 创建测试记录。
- **Worker 测试**：通过 `RunWorkerAndProcessAsync` 辅助方法启动 Worker、入队记录、等待状态变更、取消 Worker。
- **确定性**：时间字段仅做范围断言；GUID 只断言不等于 `Guid.Empty`；使用轮询等待状态变更而非固定延迟。

## 代码风格

- 遵循项目现有 C# 风格：`PascalCase` 命名空间、类名、方法名、公共字段；`_camelCase` 私有字段。
- 使用文件顶部的 `using` 指令；不要使用 `this.` 前缀访问成员。
- 构造函数注入依赖的顺序应保持与 DI 容器注册顺序一致。
- 异步方法必须返回 `Task` / `Task<T>`，以 `Async` 后缀结尾。
- 使用 `ConfigureAwait(false)` 避免同步上下文死锁。
- Scoped 服务通过 `IServiceProvider.CreateScope()` 获取，确保每次处理使用独立的作用域。
- 乐观并发冲突使用 `DbUpdateConcurrencyException` 捕获，重试时重新读取记录。
- `BackgroundService` 基类的 `ExecuteAsync` 方法不应抛出未处理异常。

## 代码评审检查清单

- [ ] 方法命名动词准确、语义清晰、无缩写。
- [ ] 外部依赖均通过接口注入，可在测试中替换。
- [ ] Scoped 服务通过 `CreateScope()` 获取，不直接使用 Singleton 中的 Scoped 服务。
- [ ] 乐观并发冲突已正确处理（标记 Processing 和 UnderReview/Failed）。
- [ ] 外层 try/catch 捕获所有异常，不影响后续记录处理。
- [ ] 日志未泄漏敏感信息；日志模板使用结构化参数。
- [ ] Mistake 提交失败不影响记录标记为 UnderReview。
- [ ] 测试命名遵循 `[方法]_[场景]_[预期]` 格式，场景覆盖成功、失败、边界、异常。
- [ ] 无编译警告；`dotnet build --configuration Release` 通过。
