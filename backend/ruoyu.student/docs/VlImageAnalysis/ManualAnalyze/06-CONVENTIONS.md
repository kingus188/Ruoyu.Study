# ManualAnalyze — 约定与规范 (CONVENTIONS)

## 命名约定

- **命名空间**：服务层使用 `Ruoyu.Study.Student.Service`；gRPC 定义使用 `Ruoyu.Study.Student.Contract.Protos`。
- **类名**：gRPC 服务实现采用 `StudentManagementGrpcServiceImpl`；Proto 消息采用 `AnalyzeUploadRecordRequest`/`AnalyzeUploadRecordResponse`/`AnalyzeImageGroup`。
- **方法名**：gRPC 方法采用 PascalCase，与 Proto RPC 名称一致（如 `AnalyzeUploadRecord`）。
- **Proto 字段**：使用 `snake_case`（如 `record_id`、`error_message`、`raw_response`、`image_indices`），由 gRPC 工具自动转换为 PascalCase C# 属性。
- **字段**：私有依赖注入字段采用 `_camelCase` 下划线前缀（如 `_uploadRecordRepository`、`_uploadAnalyzer`）。

## 日志和安全要求

- **禁止记录敏感信息**：不得在日志中记录 VL API 密钥、完整图片数据；`studentId` 仅在错误上下文中记录。
- **日志级别**：
  - `Information`：手动分析调用（可通过关键字 `AnalyzeUploadRecord` 搜索）。
  - `Warning`：无图片记录。
  - `Error`：分析器异常。
- **安全**：仅管理员可调用手动分析接口；接口通过 StudentManagementGrpcService 暴露，需要管理员身份验证。
- **错误消息**：gRPC 错误使用标准 `StatusCode`（`InvalidArgument`、`NotFound`）；业务错误通过 `error_message` 字段返回。

## 错误消息格式约定

| 场景 | 消息文本 |
| --- | --- |
| record_id 格式无效 | `"Invalid record_id format"`（StatusCode.InvalidArgument） |
| 记录不存在 | `"Upload record not found"`（StatusCode.NotFound） |
| 记录无图片 | `"该记录没有图片"`（Success=true, Skipped=true） |
| 分析器异常 | `ex.Message`（Success=false, ErrorMessage） |

## 测试工具要求

- **框架**：`xUnit` 2.x。
- **Mock**：`Moq` 4.x；外部接口（Repository、Analyzer）必须通过 Mock 替换。
- **断言风格**：使用 xUnit 内置 `Assert`；gRPC 错误使用 `Assert.Throws<RpcException>`。
- **异步**：测试方法必须为 `async Task`，使用 `await` 调用被测代码。
- **测试命名**：`[被测方法]_[场景]_[预期行为]`，如 `AnalyzeUploadRecord_InvalidRecordId_ShouldThrowInvalidArgument`。
- **Mock ServerCallContext**：使用 `Mock<ServerCallContext>` 或测试辅助方法创建。

## 代码风格

- 遵循项目现有 C# 风格：`PascalCase` 命名空间、类名、方法名；`_camelCase` 私有字段。
- gRPC 方法使用 `override` 关键字，返回 `Task<T>`。
- 参数校验前置，使用 `RpcException` 抛出 gRPC 错误。
- 业务异常捕获后转换为 `AnalyzeUploadRecordResponse` 的 `Success=false`，不向 gRPC 层抛出。
- Proto 消息字段编号一旦发布不得修改，只能新增。
- 使用 `ConfigureAwait(false)` 避免同步上下文死锁。

## 代码评审检查清单

- [ ] gRPC 方法不修改记录状态，不调用 Mistake 服务。
- [ ] 参数校验前置（record_id 格式、记录存在性）。
- [ ] 异常捕获后转换为错误响应，不向 gRPC 层抛出业务异常。
- [ ] Proto 消息字段与代码使用一致。
- [ ] 日志未泄漏敏感信息。
- [ ] 测试覆盖成功、失败、边界场景。
- [ ] 无编译警告；`dotnet build --configuration Release` 通过。
