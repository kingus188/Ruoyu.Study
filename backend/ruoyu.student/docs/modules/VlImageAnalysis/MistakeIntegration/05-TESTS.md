# MistakeIntegration — 测试计划 (TESTS)

测试工具：`xUnit + Moq`。现有测试文件：`test/Workers/UploadAnalysisWorkerTests.cs`（Worker 层测试，包含 Mistake 提交验证）。

## 单元测试 — Given-When-Then 格式

### UT-01 Worker 逐组提交错题（验证 SPEC FR-01/FR-02）

- **Given**：Mock `IUploadAnalyzer` 返回 2 个分组（语文[0,1]、英语[2]）；Mock `IMistakeSubmitter` 返回 `Success=true`。
- **When**：Worker 处理该记录。
- **Then**：`IMistakeSubmitter.SubmitMistakeUploadAsync` 被调用 2 次；第 1 次 `subject=1, grade=7, imagePaths.Count=2`；第 2 次 `subject=3, grade=7, imagePaths.Count=1`；`sourceUploadId` 均为 `record.Id.ToString()`。

### UT-02 Mistake 提交失败不影响其他分组（验证 SPEC FR-07）

- **Given**：Mock `IUploadAnalyzer` 返回 2 个分组；Mock `IMistakeSubmitter` 第 1 次抛出 `RpcException`，第 2 次返回 `Success=true`。
- **When**：Worker 处理该记录。
- **Then**：第 2 次调用仍被执行；记录最终标记为 UnderReview。

### UT-03 Mistake 返回 success=false 记录警告（验证 SPEC FR-07）

- **Given**：Mock `IMistakeSubmitter` 返回 `Success=false, ErrorMessage="已存在"`。
- **When**：Worker 处理该记录。
- **Then**：Worker 记录 Warning 日志；继续处理下一个分组；记录最终标记为 UnderReview。

### UT-04 comments 为 null 时传空字符串（验证 SPEC FR-08）

- **Given**：分组 `Description` 为 null，记录 `Comments` 也为 null。
- **When**：Worker 调用 `SubmitMistakeUploadAsync`。
- **Then**：`comments` 参数为空字符串。

### UT-05 GrpcMistakeSubmitter 构造请求正确（验证 SPEC FR-03/FR-04）

- **Given**：Mock `MistakeGrpcServiceClient`；调用 `SubmitMistakeUploadAsync("student-1", 2, 7, ["path1"], "数学题", "record-123", ct)`。
- **When**：验证 gRPC 请求消息。
- **Then**：`request.StudentId == "student-1"`；`request.Subject == 2`；`request.Grade == 7`；`request.ImagePaths` 包含 ["path1"]；`request.Comments == "数学题"`；`request.SourceUploadId == "record-123"`。

### UT-06 幂等性验证（验证 SPEC FR-06）

- **Given**：同一 `sourceUploadId` 第二次调用 `SubmitMistakeUploadAsync`。
- **When**：Mistake 服务返回 `Success=true` 和已存在的 `CreatedItemIds`。
- **Then**：不创建新的错题条目（由 Mistake 服务端保证）。

## 边界和异常测试

- EX-01 `imagePaths` 为空列表 → Worker 层已过滤，不会传入。
- EX-02 `sourceUploadId` 为空字符串 → 由 Mistake 服务端处理。
- EX-03 gRPC 调用超时 → `RpcException` 向上传播到 Worker。
- EX-04 Mistake 服务不可用 → `RpcException` 向上传播到 Worker，Worker 记录 Error 日志。
