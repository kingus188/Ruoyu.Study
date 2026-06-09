# UploadRecord — 约定与规范 (CONVENTIONS)

## 命名约定

- **命名空间**：领域代码使用 `Ruoyu.Study.Student.Domain.*`；数据库层使用 `Ruoyu.Study.Student.Database.*`；公共 OSS 组件使用 `Ruoyu.Study.Common.Oss`。
- **类名**：领域服务采用 `XxxDomainService`；模型采用 `XxxModel`；仓储接口采用 `IXxxRepository`；仓储实现采用 `XxxRepository`；枚举使用 PascalCase（如 `UploadStatus`）。
- **方法名**：动词开头，遵循 `[动词][名词][Async]`，如 `UploadImagesAsync`、`GetUploadRecordAsync`、`MarkUploadRecordCompletedAsync`、`RemoveImageFromRecordAsync`。
- **返回值类**：采用 `XxxResult`，包含 `Success` 布尔、可选的 `Message/ErrorMessage`、业务相关的强类型字段（如 `Record`、`Duplicates`、`RecordDeleted`、`RemainingImageCount`）。
- **私有方法**：采用 PascalCase；纯函数（如 `ComputeSha256Hash`）使用 `static`；安全包装（如 `SafeDeleteOssFileAsync`）使用 `Safe` 前缀以显式表示内部使用 `try/catch`。
- **字段**：私有依赖注入字段采用 `_camelCase` 下划线前缀（如 `_uploadRecordRepository`、`_ossService`、`_logger`）。
- **数据库**：表名 `image_upload_record` 小写蛇形；JSON 列 `image_paths`、`image_rotations`；时间列 `created_at`、`updated_at`；并发字段 `version`。
- **OSS 路径**：`uploads/{studentId}/{YYYY}/{MM}/{DD}/{recordId}/upload_{index}.jpg`，禁止在路径中出现可预测的用户隐私（如学号明文已脱敏）。

## 日志和安全要求

- **禁止记录敏感信息**：不得在日志中记录图片字节、图片哈希的完整字符串、完整的 OSS 访问签名或临时凭证；`studentId` 仅在错误上下文中记录，且不得与姓名/手机号等身份信息同时出现。
- **日志级别**：
  - `Trace`：详细调试信息（仅本地开发启用）。
  - `Information`：关键状态流转，例如记录被退回、完成。
  - `Warning`：OSS 删除失败等非致命错误；使用 `SafeDeleteOssFileAsync` 内部记录。
  - `Error`：事务失败、OSS 上传失败、回滚失败。必须包含 `RecordId` 与 `StudentId` 结构化属性以便排查。
- **路径安全**：`studentId` 在拼接 OSS 路径前必须经过基础判空与非法字符过滤（如 `Path.GetInvalidFileNameChars`）。
- **错误消息**：对外返回的 `Message/ErrorMessage` 字段不应包含内部异常堆栈或数据库细节，应提供面向用户的简短描述（如"记录不存在"、"记录正在处理中"、"图片索引无效"）。

## 错误消息格式约定

| 场景 | 消息文本（中文） |
| --- | --- |
| 记录按 id+studentId 查不到 | `"记录不存在"` |
| 记录处于 Processing 状态，拒绝修改 | `"记录正在处理中，无法删除图片"` / 相应的语境化文本 |
| 图片索引越界 | `"图片索引无效"` |
| OSS 路径批量移除路径与数据库记录状态不一致 | 由 `RemoveImagesFromRecordResult.ErrorMessage` 返回可读提示，具体文本由调用方定义默认值即可 |

> 注：领域服务内部 `throw` 原始异常时应保留异常类型与消息，由上层中间件统一转换为用户可见响应。

## 测试工具要求

- **框架**：`xUnit` 2.x。
- **Mock**：`Moq` 4.x；外部接口（OSS、队列、调度、日志、Option）必须通过 Mock 替换，不得在测试中访问真实外部资源。
- **断言风格**：使用 xUnit 内置 `Assert.Equal/NotEqual/True/False/NotNull/Null/Single/Empty/Contains`；避免使用第三方 fluent 断言库以保持项目一致性。
- **异步**：测试方法必须为 `async Task`，使用 `await` 调用被测代码；禁止 `Task.Wait()` / `.Result`。
- **测试命名**：`[被测方法]_[场景]_[预期行为]`，如 `UploadImagesAsync_WhenSameImageInBatch_ShouldReturnDuplicate`。
- **数据准备**：使用测试基类 `TestBase` 提供的字段（`_mockOssService`、`_imageUploadRecordRepository`、`_imageFingerprintRepository`、`_uploadAnalysisQueue`、`_mockUploadDispatcher`、`_vlOptions`、`_mockImageUploadLogger`）；在测试类构造函数中创建 `ImageUploadDomainService` 实例。
- **确定性**：时间字段仅做范围断言（如 `±5s`）；GUID 只断言不等于 `Guid.Empty`。

## 代码风格

- 遵循项目现有 C# 风格：`PascalCase` 命名空间、类名、方法名、公共字段；`_camelCase` 私有字段。
- 使用文件顶部的 `using` 指令；不要使用 `this.` 前缀访问成员。
- 构造函数注入依赖的顺序应保持与 DI 容器注册顺序一致。
- 异步方法必须返回 `Task` / `Task<T>`，以 `Async` 后缀结尾。
- `switch`/模式匹配表达式可用于简单分支；复杂条件使用 `if/else` 并辅以注释。
- 公共方法在必要时应提供参数 guard（例如 `page<=0`、`pageSize<=0`、`pageSize>100` 的默认值回退）。
- 禁止在领域服务中暴露 `DbContext` 或直接执行 SQL；所有数据访问必须通过仓储接口。
- JSON 字段（`image_paths`、`image_rotations`）在仓储层使用显式的 `JsonSerializer.Serialize/Parse`，并对脏数据做兼容解析（null、空字符串、非 JSON 字符串、单元素、数组）。
- 数据库并发字段 `version` 在 `UpdateAsync` 中自增并在 EF Core Entry 上设置 `OriginalValue`，以保证乐观并发检测生效。
- 所有 `IDisposable` 资源（如 `MemoryStream`、`Image`）必须在 `using` 语句中使用。

## 代码评审检查清单

- [ ] 方法命名动词准确、语义清晰、无缩写。
- [ ] 外部依赖均通过接口注入，可在测试中替换。
- [ ] `Processing` 状态的写操作前置检查已存在。
- [ ] 数据库写入通过 `IUnitOfWork.SaveChangesAsync` 一次性提交，无部分写入。
- [ ] OSS 失败路径已回滚；回滚中的 OSS 删除失败被捕获并记录警告。
- [ ] 日志未泄漏敏感信息；日志模板使用结构化参数（如 `_logger.LogError(ex, "... RecordId={RecordId}", id)`）。
- [ ] 测试命名遵循 `[方法]_[场景]_[预期]` 格式，场景覆盖成功、失败、边界、异常。
- [ ] 无编译警告；`dotnet build --configuration Release` 通过。
