# ManualAnalyze — 测试计划 (TESTS)

测试工具：`xUnit + Moq`。当前无独立测试文件（`StudentManagementGrpcServiceImplTests.cs` 未创建），以下测试场景待实现。

## 单元测试 — Given-When-Then 格式

### UT-01 无效 record_id 返回 InvalidArgument（验证 SPEC FR-02）

- **Given**：`AnalyzeUploadRecordRequest { RecordId = "invalid-guid" }`。
- **When**：调用 `AnalyzeUploadRecord(request, context)`。
- **Then**：抛出 `RpcException`，`StatusCode == InvalidArgument`，消息包含 "Invalid record_id format"。

### UT-02 记录不存在返回 NotFound（验证 SPEC FR-03）

- **Given**：Mock `_uploadRecordRepository.GetByIdAsync` 返回 null。
- **When**：调用 `AnalyzeUploadRecord(request, context)`。
- **Then**：抛出 `RpcException`，`StatusCode == NotFound`，消息包含 "Upload record not found"。

### UT-03 无图片记录返回跳过（验证 SPEC FR-04）

- **Given**：Mock `_uploadRecordRepository.GetByIdAsync` 返回 `ImagePaths` 为空列表的记录。
- **When**：调用 `AnalyzeUploadRecord(request, context)`。
- **Then**：`response.Success == true`；`response.Skipped == true`；`response.ErrorMessage == "该记录没有图片"`。

### UT-04 分析成功返回分组结果（验证 SPEC FR-05/FR-06）

- **Given**：Mock `_uploadRecordRepository.GetByIdAsync` 返回含图片的记录；Mock `_uploadAnalyzer.AnalyzeAsync` 返回含分组的 `AnalysisResult`。
- **When**：调用 `AnalyzeUploadRecord(request, context)`。
- **Then**：`response.Success == true`；`response.Groups.Count >= 1`；`response.RawResponse` 非空；`response.Skipped == false`。

### UT-05 分析失败返回错误消息（验证 SPEC FR-07）

- **Given**：Mock `_uploadAnalyzer.AnalyzeAsync` 抛出 `InvalidOperationException("VL API error")`。
- **When**：调用 `AnalyzeUploadRecord(request, context)`。
- **Then**：`response.Success == false`；`response.ErrorMessage` 包含 "VL API error"。

### UT-06 不修改记录状态（验证 SPEC FR-08）

- **Given**：一条 Pending 状态的记录；Mock 分析器返回成功结果。
- **When**：调用 `AnalyzeUploadRecord(request, context)`。
- **Then**：`_uploadRecordRepository.UpdateAsync` 未被调用；记录状态仍为 Pending。

### UT-07 不提交错题（验证 SPEC FR-09）

- **Given**：Mock 分析器返回含分组的成功结果。
- **When**：调用 `AnalyzeUploadRecord(request, context)`。
- **Then**：`IMistakeSubmitter.SubmitMistakeUploadAsync` 未被调用。

### UT-08 分组字段映射正确（验证 SPEC FR-10）

- **Given**：Mock 分析器返回 1 个分组 `ImageGroup { ImageIndices=[0,1], Subject=2, Grade=7, Description="数学题" }`。
- **When**：调用 `AnalyzeUploadRecord(request, context)`。
- **Then**：`response.Groups[0].ImageIndices` 包含 [0, 1]；`Subject == 2`；`Grade == 7`；`Description == "数学题"`。

## 边界和异常测试

- EX-01 `RecordId` 为空字符串 → 抛出 `RpcException(StatusCode.InvalidArgument)`。
- EX-02 `RecordId` 为 null → 抛出 `RpcException(StatusCode.InvalidArgument)`。
- EX-03 分析器返回 `Skipped=true` → `response.Skipped == true`，`Groups` 为空。
- EX-04 分析器返回空分组（`HasGroups=false`）→ `response.Groups` 为空，`Success == true`。
