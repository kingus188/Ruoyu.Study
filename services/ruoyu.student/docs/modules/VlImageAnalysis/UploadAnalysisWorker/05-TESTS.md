# UploadAnalysisWorker — 测试计划 (TESTS)

测试工具：`xUnit + Moq`。测试基类：`TestBase`（提供 EF Core 测试数据库上下文）。现有测试文件：`test/Workers/UploadAnalysisWorkerTests.cs`。

## 单元测试 — Given-When-Then 格式

### UT-01 分析器跳过时标记 UnderReview（验证 SPEC FR-07）

- **Given**：一条 Pending 状态、含 1 张图片的记录；Mock `IUploadAnalyzer` 返回 `Skipped=true`。
- **When**：Worker 处理该记录。
- **Then**：记录状态变为 `UnderReview`；`IMistakeSubmitter` 未被调用。

### UT-02 分析器返回分组时提交错题（验证 SPEC FR-08）

- **Given**：一条 Pending 状态、含 3 张图片的记录；Mock `IUploadAnalyzer` 返回 2 个分组（语文[0,1]、英语[2]）。
- **When**：Worker 处理该记录。
- **Then**：`IMistakeSubmitter.SubmitMistakeUploadAsync` 被调用 2 次；第 1 次 `subject=1, imagePaths.Count=2`；第 2 次 `subject=3, imagePaths.Count=1`；`sourceUploadId` 均为 `record.Id.ToString()`。

### UT-03 记录状态非 Pending 时跳过（验证 SPEC FR-03）

- **Given**：一条 UnderReview 状态的记录。
- **When**：Worker 处理该记录。
- **Then**：`IMistakeSubmitter` 未被调用；记录状态保持 UnderReview。

### UT-04 分析器抛异常时标记 Failed（验证 SPEC FR-10）

- **Given**：一条 Pending 状态、含 1 张图片的记录；Mock `IUploadAnalyzer` 抛出 `InvalidOperationException("VL down")`。
- **When**：Worker 处理该记录。
- **Then**：记录状态变为 `Failed`。

### UT-05 图片路径为空时标记 UnderReview（验证 SPEC FR-06）

- **Given**：一条 Pending 状态、无图片的记录。
- **When**：Worker 处理该记录。
- **Then**：记录状态变为 `UnderReview`。

### UT-06 VL 未配置时标记 UnderReview（验证 SPEC FR-05）

- **Given**：`VlAnalyzerOptions.IsConfigured=false`；一条 Pending 状态、含图片的记录。
- **When**：Worker 处理该记录。
- **Then**：记录状态变为 `UnderReview`；`IUploadAnalyzer` 未被调用。

### UT-07 Mistake 提交失败不影响标记 UnderReview（验证 SPEC FR-09）

- **Given**：一条 Pending 状态、含图片的记录；Mock `IUploadAnalyzer` 返回分组；Mock `IMistakeSubmitter` 抛出异常。
- **When**：Worker 处理该记录。
- **Then**：记录状态仍变为 `UnderReview`；Error 日志被记录。

### UT-08 记录不存在时跳过（验证 SPEC FR-03）

- **Given**：队列中有一个不存在的记录 ID。
- **When**：Worker 处理该记录。
- **Then**：记录 Warning 日志；不抛异常；继续处理下一条。

### UT-09 启动恢复 Processing 记录（验证 SPEC FR-02）

- **Given**：数据库中存在 Processing 状态的残留记录。
- **When**：Worker 启动。
- **Then**：残留记录被重置为 Pending 并重新入队。

### UT-10 启动恢复 Pending 记录入队（验证 SPEC FR-02）

- **Given**：数据库中存在 Pending 状态的记录。
- **When**：Worker 启动。
- **Then**：Pending 记录被入队等待处理。

## 集成测试

### IT-01 端到端处理流程

1. 使用真实测试数据库上下文与 Mock 分析器/提交器。
2. 创建一条 Pending 记录并入队。
3. Worker 处理后记录状态变为 UnderReview。
4. `IMistakeSubmitter` 被正确调用。

## 边界和异常测试

- EX-01 记录 ID 在数据库中不存在 → 跳过，不抛异常。
- EX-02 标记 Processing 时遇到 `DbUpdateConcurrencyException` → 跳过该记录。
- EX-03 标记 UnderReview 时遇到 `DbUpdateConcurrencyException` → 乐观重试最多 3 次。
- EX-04 分析器返回空分组（`HasGroups=false`）→ 标记为 UnderReview。
- EX-05 分组中 `ImageIndices` 为空 → 跳过该分组。
- EX-06 分组中 `ImageIndices` 越界 → 过滤后选取有效路径，有效路径为空则跳过。
- EX-07 Worker 取消令牌触发 → 退出循环，记录 "Worker stopped" 日志。

## 现有测试映射（到 SPEC 功能要求）

| 测试方法 | 验证 SPEC 项 |
| --- | --- |
| `ProcessRecord_WhenAnalyzerSkips_ShouldMarkUnderReview` | FR-07 |
| `ProcessRecord_WhenAnalyzerReturnsGroups_ShouldCallMistakeForEachGroup` | FR-08 |
| `ProcessRecord_WhenRecordStatusIsNotPending_ShouldSkip` | FR-03 |
| `ProcessRecord_WhenAnalyzerThrows_ShouldMarkFailed` | FR-10 |
| `ProcessRecord_WhenImagePathsEmpty_ShouldMarkUnderReview` | FR-06 |
