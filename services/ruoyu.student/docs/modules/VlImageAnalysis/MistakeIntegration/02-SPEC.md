# MistakeIntegration — 详细需求规格 (SPEC)

## 功能概述和用户故事

**概述**：错题服务集成是 VlImageAnalysis 模块与 Mistake 服务之间的桥梁，负责将 VL 分析的分组结果通过 gRPC 提交到 Mistake 服务创建错题条目。

**用户故事 1（自动创建错题）**：当 VL 分析完成并得到分组结果后，Worker 逐组调用 `IMistakeSubmitter.SubmitMistakeUploadAsync`，将学科、年级、图片路径、备注等信息提交到 Mistake 服务，由 Mistake 服务创建错题条目。

**用户故事 2（幂等保证）**：当网络抖动或 Worker 重试导致同一 `sourceUploadId` 被多次提交时，Mistake 服务基于 `source_upload_id` 检查已存在的 mistake_item，直接返回现有列表而不重复创建。

## 功能要求清单（可独立测试）

- [x] FR-01 能通过 `IMistakeSubmitter.SubmitMistakeUploadAsync` 接口提交错题。
- [x] FR-02 接口参数包含 `studentId`、`subject`、`grade`、`imagePaths`、`comments`、`sourceUploadId`、`cancellationToken`。
- [x] FR-03 `GrpcMistakeSubmitter` 通过 `MistakeGrpcServiceClient` 调用 `SubmitMistakeUpload` RPC。
- [x] FR-04 请求消息 `SubmitMistakeUploadRequest` 包含 `student_id`、`subject`、`grade`、`image_paths`、`comments`、`source_upload_id`。
- [x] FR-05 响应消息 `SubmitMistakeUploadResponse` 包含 `success`、`error_message`、`created_item_ids`。
- [x] FR-06 同一 `source_upload_id` 多次调用不会重复创建错题（Mistake 服务端幂等保证）。
- [x] FR-07 gRPC 调用失败时抛出异常，由 Worker 捕获并记录日志。
- [x] FR-08 `comments` 为 null 时传空字符串给 Mistake 服务。

## 详细的验收标准（可自动验证）

- AC-FR-01：调用 `SubmitMistakeUploadAsync("student-1", 1, 7, ["path1", "path2"], "语文题", "record-123", ct)` 返回 `SubmitMistakeUploadResponse`。
- AC-FR-02：请求消息的 `StudentId == "student-1"`、`Subject == 1`、`Grade == 7`、`ImagePaths` 包含 ["path1", "path2"]、`Comments == "语文题"`、`SourceUploadId == "record-123"`。
- AC-FR-03：`GrpcMistakeSubmitter` 调用 `_client.SubmitMistakeUploadAsync(request, cancellationToken: ct)`。
- AC-FR-04：请求消息字段与 Proto 定义一致。
- AC-FR-05：响应消息的 `Success == true` 时，`CreatedItemIds` 非空。
- AC-FR-06：同一 `sourceUploadId` 第二次调用时，Mistake 服务返回已存在的 item ID 列表（不创建新条目）。
- AC-FR-07：gRPC 调用抛出 `RpcException` 时，异常向上传播到 Worker。
- AC-FR-08：`comments` 为 null 时，`request.Comments == ""`。

## 非功能需求

- **性能**：gRPC 调用超时由 gRPC 客户端配置控制；每次分析通常只调用一次 Mistake 服务（每个分组一次）。
- **安全**：gRPC 通道使用内部服务地址；无需额外认证（服务间调用已受网络隔离保护）。
- **可靠性**：gRPC 调用失败时异常向上传播，由 Worker 决定处理策略（记录日志但不影响其他分组）。
- **可观测性**：Worker 层记录 Mistake 提交成功/失败的日志。

## 测试策略

- **覆盖率目标**：`GrpcMistakeSubmitter` 代码行覆盖率 ≥ 80%。
- **必须测试的错误路径**：gRPC 调用失败、comments 为 null、空 imagePaths。
- **测试环境要求**：使用 `xUnit + Moq` 进行单元测试；Mock `MistakeGrpcServiceClient`。
- **禁止事项**：不得在测试中调用真实 Mistake gRPC 服务。

## gRPC 消息定义

```protobuf
// ruoyu.mistake/src/Contract/Protos/mistake.proto
message SubmitMistakeUploadRequest {
  string student_id = 1;
  int32 subject = 2;
  int32 grade = 3;
  repeated string image_paths = 4;
  string comments = 5;
  string source_upload_id = 6;
}

message SubmitMistakeUploadResponse {
  bool success = 1;
  string error_message = 2;
  repeated string created_item_ids = 3;
}
```
