# MistakeIntegration — 约定与规范 (CONVENTIONS)

## 命名约定

- **命名空间**：Host 层使用 `Ruoyu.Study.Student.Host.Services.VlImageAnalysis`；Mistake Proto 使用 `Ruoyu.Study.Mistake.Contract.Protos`。
- **类名**：接口采用 `IMistakeSubmitter`；gRPC 实现采用 `GrpcMistakeSubmitter`。
- **方法名**：动词开头，遵循 `[动词][名词][Async]`，如 `SubmitMistakeUploadAsync`。
- **Proto 字段**：使用 `snake_case`（如 `student_id`、`source_upload_id`、`image_paths`、`created_item_ids`），由 gRPC 工具自动转换为 PascalCase C# 属性。
- **字段**：私有依赖注入字段采用 `_camelCase` 下划线前缀（如 `_client`）。

## 日志和安全要求

- **禁止记录敏感信息**：不得在日志中记录完整 OSS 路径签名；`studentId` 仅在错误上下文中记录。
- **日志级别**：
  - `Information`：错题创建成功（由 Worker 层记录）。
  - `Warning`：Mistake 返回 `success=false`（由 Worker 层记录）。
  - `Error`：gRPC 调用异常（由 Worker 层记录）。
- **安全**：gRPC 通道使用内部服务地址；无需额外认证（服务间调用已受网络隔离保护）。
- **错误消息**：Mistake 返回的 `error_message` 直接记录到日志，不修改。

## 错误消息格式约定

| 场景 | 处理方式 |
| --- | --- |
| gRPC 调用失败 | `RpcException` 向上传播到 Worker，Worker 记录 Error 日志 |
| Mistake 返回 success=false | Worker 记录 Warning 日志，包含 `ErrorMessage` |
| comments 为 null | 传空字符串给 Mistake 服务 |

## 测试工具要求

- **框架**：`xUnit` 2.x。
- **Mock**：`Moq` 4.x；`IMistakeSubmitter` 通过 Mock 替换，测试 Worker 层逻辑。
- **断言风格**：使用 xUnit 内置 `Assert`；验证 Moq 调用参数使用 `It.IsAny<T>()` 或具体值匹配。
- **异步**：测试方法必须为 `async Task`，使用 `await` 调用被测代码。
- **测试命名**：`[被测方法]_[场景]_[预期行为]`，如 `ProcessRecord_WhenAnalyzerReturnsGroups_ShouldCallMistakeForEachGroup`。
- **数据准备**：使用测试基类 `TestBase` 提供的字段；Mock `IMistakeSubmitter` 返回 `SubmitMistakeUploadResponse`。

## 代码风格

- 遵循项目现有 C# 风格：`PascalCase` 命名空间、类名、方法名；`_camelCase` 私有字段。
- 接口与实现在同一文件中（`IMistakeSubmitter.cs`），因为实现较简单。
- gRPC 请求构造使用对象初始化器 + `AddRange` 添加重复字段。
- `comments` 为 null 时使用 `?? string.Empty` 转换。
- `CancellationToken` 透传给 gRPC 客户端调用。
- 使用 `ConfigureAwait(false)` 避免同步上下文死锁。

## 代码评审检查清单

- [ ] 接口签名与 DESIGN 一致（参数类型、顺序、返回值）。
- [ ] gRPC 请求字段映射正确（Proto 字段名 → C# 属性名）。
- [ ] `comments` 为 null 时传空字符串。
- [ ] `CancellationToken` 透传给 gRPC 客户端。
- [ ] gRPC 调用异常向上传播，不在 GrpcMistakeSubmitter 中吞异常。
- [ ] DI 注册方式正确（Singleton + AddGrpcClient）。
- [ ] 测试覆盖成功、失败、边界场景。
- [ ] 无编译警告；`dotnet build --configuration Release` 通过。
