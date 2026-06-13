# ManualAnalyze — 详细需求规格 (SPEC)

## 功能概述和用户故事

**概述**：手动触发分析是管理员通过 gRPC API 对单条上传记录触发 VL 分析的功能，用于调试和预览。与自动分析的核心区别在于：不修改记录状态、不提交错题、返回完整分析结果。

**用户故事 1（调试场景）**：作为管理员，当自动分析结果不理想时，我通过手动分析 API 重新触发分析，查看原始 AI 响应和分组结果，判断是模型问题还是数据问题。

**用户故事 2（预览场景）**：作为管理员，在决定是否手动提交错题前，我先通过手动分析 API 预览分析结果，确认识别准确性。

## 功能要求清单（可独立测试）

- [x] FR-01 能通过 gRPC `AnalyzeUploadRecord` 接口接收 `record_id` 参数。
- [x] FR-02 能校验 `record_id` 格式，无效时返回 `StatusCode.InvalidArgument`。
- [x] FR-03 能查询上传记录，不存在时返回 `StatusCode.NotFound`。
- [x] FR-04 能检查记录图片路径，无图片时返回 `success=true, skipped=true`。
- [x] FR-05 能调用 `IUploadAnalyzer.AnalyzeAsync` 进行分析（与 Worker 使用相同分析器）。
- [x] FR-06 分析成功时返回 `success=true`，包含 `groups`、`raw_response`、`skipped` 字段。
- [x] FR-07 分析失败时返回 `success=false`，包含 `error_message` 字段。
- [x] FR-08 不修改上传记录的状态。
- [x] FR-09 不调用 `IMistakeSubmitter` 提交错题。
- [x] FR-10 返回的 `groups` 中每个 `AnalyzeImageGroup` 包含 `image_indices`、`subject`、`grade`、`description`。

## 详细的验收标准（可自动验证）

- AC-FR-01：调用 `AnalyzeUploadRecord(new AnalyzeUploadRecordRequest { RecordId = "valid-guid" })` 返回 `AnalyzeUploadRecordResponse`。
- AC-FR-02：调用 `AnalyzeUploadRecord(new AnalyzeUploadRecordRequest { RecordId = "invalid" })` 抛出 `RpcException(StatusCode.InvalidArgument)`。
- AC-FR-03：调用 `AnalyzeUploadRecord(new AnalyzeUploadRecordRequest { RecordId = nonexistentGuid })` 抛出 `RpcException(StatusCode.NotFound)`。
- AC-FR-04：记录无图片时返回 `Success=true, Skipped=true, ErrorMessage="该记录没有图片"`。
- AC-FR-05：分析成功时 `Success=true`，`Groups` 非空，`RawResponse` 非空。
- AC-FR-06：分析成功时记录状态未被修改（仍为原状态）。
- AC-FR-07：分析失败时 `Success=false`，`ErrorMessage` 包含异常消息。
- AC-FR-08：调用前后记录 `Status` 字段不变。
- AC-FR-09：`IMistakeSubmitter` 未被调用。
- AC-FR-10：`Groups[i].ImageIndices`、`Subject`、`Grade`、`Description` 与分析结果一致。

## 非功能需求

- **性能**：手动分析同样会压缩图片和调用 VL API，超时时间与自动分析相同（60 秒）；不会阻塞其他用户的上传操作。
- **安全**：仅管理员可调用手动分析接口；接口通过 StudentManagementGrpcService 暴露，需要管理员身份验证。
- **可靠性**：分析失败不影响记录状态；异常被捕获并转换为错误响应。
- **可观测性**：手动调用会记录详细日志，可通过关键字 `AnalyzeUploadRecord` 搜索。

## 测试策略

- **覆盖率目标**：`StudentManagementGrpcServiceImpl.AnalyzeUploadRecord` 代码行覆盖率 ≥ 80%。
- **必须测试的错误路径**：无效 record_id、记录不存在、无图片、分析器抛异常。
- **测试环境要求**：使用 `xUnit + Moq` 进行单元测试；Mock `IUploadAnalyzer` 和 `IImageUploadRecordRepository`。
- **禁止事项**：不得在测试中调用真实 VL API；不得访问真实数据库。

## 与自动分析的对比

| 特性 | 自动分析 (Worker) | 手动触发 (ManualAnalyze) |
| --- | --- | --- |
| 触发方式 | 上传记录创建/追加时自动入队 | 管理员手动调用 gRPC API |
| 状态修改 | 标记为 Processing → UnderReview/Failed | **不修改**记录状态 |
| 错题提交 | 调用 Mistake 服务提交错题 | **不提交**错题 |
| 返回内容 | 仅状态变化 | 完整的分析结果（groups, raw_response, skipped） |
| 日志 | 记录分析过程 | 记录分析过程 |
