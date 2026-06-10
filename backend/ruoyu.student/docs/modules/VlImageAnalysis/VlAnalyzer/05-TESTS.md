# VlAnalyzer — 测试计划 (TESTS)

测试工具：`xUnit + Moq`。现有测试文件：`test/Services/VlUploadAnalyzerTests.cs`（VlUploadAnalyzer 单元测试）、`test/Workers/UploadAnalysisWorkerTests.cs`（Worker 层测试）。

## 单元测试 — Given-When-Then 格式

### UT-01 空路径分析返回跳过（验证 SPEC FR-02）

- **Given**：`imagePaths` 为空列表。
- **When**：调用 `AnalyzeAsync("student-1", [])`。
- **Then**：`result.Skipped == true`；`result.Groups.Count == 0`。

### UT-02 null 路径分析返回跳过（验证 SPEC FR-02）

- **Given**：`imagePaths` 为 null。
- **When**：调用 `AnalyzeAsync("student-1", null)`。
- **Then**：`result.Skipped == true`；`result.Groups.Count == 0`。

### UT-03 图片压缩到长边 768px（验证 SPEC FR-03）

- **Given**：一张 1536x1024 的 JPEG 图片字节数组。
- **When**：调用 `CompressImage(bytes)`。
- **Then**：压缩后图片宽度 = 768，高度 = 512（保持宽高比）。

### UT-04 小图片不放大（验证 SPEC FR-03）

- **Given**：一张 200x100 的 JPEG 图片字节数组。
- **When**：调用 `CompressImage(bytes)`。
- **Then**：压缩后图片尺寸仍为 200x100。

### UT-05 Base64 编码格式正确（验证 SPEC FR-04）

- **Given**：Mock `IOssService.DownloadAsync` 返回有效 JPEG 流。
- **When**：调用 `LoadImagesAsBase64Async(["path1"])`。
- **Then**：返回列表中每个元素以 `data:image/jpeg;base64,` 开头。

### UT-06 提示词包含学科和年级（验证 SPEC FR-05）

- **Given**：`totalImageCount = 3`。
- **When**：调用 `BuildPrompt(3)`。
- **Then**：提示词包含 "3 张图片"、学科列表（1=语文...9=政治）、年级列表（1=小学1年级...12=高中3年级）。

### UT-07 API 成功响应解析（验证 SPEC FR-11/FR-12）

- **Given**：Mock `IHttpClientFactory` 返回包含有效 JSON 的成功响应。
- **When**：调用 `AnalyzeAsync("student-1", ["path1", "path2"])`。
- **Then**：`result.Skipped == false`；`result.Groups.Count >= 1`；`result.RawResponse` 非空。

### UT-08 API 返回空 choices（验证 SPEC FR-11）

- **Given**：Mock API 返回 `{"choices": []}`。
- **When**：调用 `AnalyzeAsync`。
- **Then**：`result.Groups.Count == 0`；`result.Skipped == false`。

### UT-09 响应解析失败（验证 SPEC FR-12）

- **Given**：Mock API 返回 `{"choices": [{"message": {"content": "no json here"}}]}`。
- **When**：调用 `AnalyzeAsync`。
- **Then**：`result.Groups.Count == 0`；`result.Skipped == false`。

### UT-10 索引越界过滤（验证 SPEC FR-13）

- **Given**：Mock API 返回包含 `imageIndices: [0, 99]` 的分组（totalImageCount=2）。
- **When**：调用 `AnalyzeAsync`。
- **Then**：分组中只保留索引 0，索引 99 被过滤。

### UT-11 学科/年级范围外回退（验证 SPEC FR-14）

- **Given**：Mock API 返回 `subject: 0, grade: 99`。
- **When**：调用 `AnalyzeAsync`。
- **Then**：`group.Subject == 1`（回退默认值）；`group.Grade == 7`（回退默认值）。

### UT-12 重复索引处理（验证 SPEC FR-15）

- **Given**：Mock API 返回两个分组，第一个 `imageIndices: [0, 1]`，第二个 `imageIndices: [1, 2]`。
- **When**：调用 `AnalyzeAsync`。
- **Then**：第二个分组中重复的索引 1 被移除，保留索引 2，分组不被整体跳过；最终第二个分组 `ImageIndices == [2]`。

### UT-13 4xx 客户端错误不重试（验证 SPEC FR-09）

- **Given**：Mock API 返回 400 Bad Request。
- **When**：调用 `AnalyzeAsync`。
- **Then**：抛出 `InvalidOperationException`；HTTP 请求只发送 1 次（不重试）。

### UT-14 5xx 服务端错误重试（验证 SPEC FR-08）

- **Given**：Mock API 连续返回 500 Internal Server Error（MaxRetries=2）。
- **When**：调用 `AnalyzeAsync`。
- **Then**：抛出异常；HTTP 请求发送 3 次（1 + 2 次重试）。

### UT-15 OSS 下载失败整体失败（验证 SPEC FR-17）

- **Given**：Mock `IOssService.DownloadAsync` 在第 2 张图片抛出异常。
- **When**：调用 `AnalyzeAsync("student-1", ["path1", "path2"])`。
- **Then**：抛出 `InvalidOperationException`；消息包含图片索引 "1" 和 OSS 路径。

### UT-16 PlaceholderUploadAnalyzer 返回跳过（验证 SPEC FR-16）

- **Given**：`PlaceholderUploadAnalyzer` 实例。
- **When**：调用 `AnalyzeAsync("student-1", ["path1"])`。
- **Then**：`result.Skipped == true`；`result.Groups.Count == 0`。

## 集成测试

### IT-01 端到端分析流程

1. Mock `IOssService.DownloadAsync` 返回有效 JPEG 流。
2. Mock `IHttpClientFactory` 返回包含有效分组的成功响应。
3. 调用 `AnalyzeAsync`，断言 `Skipped=false`，`Groups` 非空，`RawResponse` 非空。

## 边界和异常测试

- EX-01 `imagePaths` 传入 null → 返回 `Skipped=true`。
- EX-02 OSS 下载抛出 `HttpRequestException` → `AnalyzeAsync` 抛出 `InvalidOperationException`。
- EX-03 API 返回非 JSON 响应 → `ParseResponse` 捕获 `JsonException`，返回空 Groups。
- EX-04 API 请求超时 → 进入重试循环。
- EX-05 所有重试耗尽 → 抛出最后一次异常。
- EX-06 响应中 `content` 为 null 或空字符串 → 返回空 Groups，`Skipped=false`。
