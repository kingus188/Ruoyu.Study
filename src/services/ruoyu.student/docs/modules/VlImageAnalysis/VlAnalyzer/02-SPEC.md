# VlAnalyzer — 详细需求规格 (SPEC)

## 功能概述和用户故事

**概述**：VL 图片分析器是 VlImageAnalysis 模块的核心分析组件，负责调用外部 VL 大模型 API，分析学生上传的错题图片，识别学科、年级并将图片按"同一道错题"分组。

**用户故事 1（系统自动识别）**：作为学生上传系统，当图片上传入队后，分析器自动下载图片、压缩、调用 VL API，返回分组结果供 Worker 提交错题；若 VL 未配置则跳过分析。

**用户故事 2（管理员调试）**：作为管理员，我通过手动分析 API 触发分析，查看原始响应和提示词，以便排查识别质量问题，但不修改记录状态。

## 功能要求清单（可独立测试）

- [x] FR-01 能接收 `studentId` 和 `imagePaths` 参数，调用 `AnalyzeAsync` 返回 `AnalysisResult`。
- [x] FR-02 当 `imagePaths` 为 null 或空列表时，返回 `Skipped=true`，`Groups` 为空列表。
- [x] FR-03 能从 OSS 下载图片并压缩到长边 768px（保持宽高比），以 JPEG 质量 85 输出。
- [x] FR-04 能将压缩后的图片以 `data:image/jpeg;base64,{base64}` 格式编码为 data URI。
- [x] FR-05 能构建包含学科/年级选项的中文提示词，要求 VL 模型返回 JSON 数组。
- [x] FR-06 能构建 OpenAI 兼容格式的请求体（model, messages, temperature, stream=false, max_tokens）。其中 `max_tokens = VlAnalyzerOptions.MaxOutputTokens`（默认 4096），目的是为当前可用的推理型模型（`mimo-v2.5`、`step-3.7-flash`）预留 reasoning 预算，避免 content 字段被截断为空。
- [x] FR-07 能通过 `IHttpClientFactory` 发送 HTTP POST 请求到 `{ApiBaseUrl}/chat/completions`。
- [x] FR-08 请求失败时自动重试，最多 `MaxRetries` 次，重试间隔 `RetryDelayMs * attempt`。
- [x] FR-09 4xx 客户端错误（除 429 TooManyRequests）立即抛出 `InvalidOperationException`，不重试。
- [x] FR-10 请求超时（`RequestTimeoutSeconds`）触发 `TaskCanceledException`，可重试。
- [x] FR-11 能解析 VL API 响应中的 `choices[0].message.content` 字段。
- [x] FR-12 能从响应文本中提取 JSON 数组（`[...]`），反序列化为 `List<ImageGroup>`。
- [x] FR-13 对 `imageIndices` 去重、范围校验（0-based, < totalImageCount），丢弃无效索引。
- [x] FR-14 对学科编号范围外值回退为 1，年级编号范围外值回退为 7。
- [x] FR-15 重复索引从分组中移除，若移除后分组仍有有效索引则保留该分组；若所有索引均重复则跳过该分组（`usedIndices` 去重逻辑）。
- [x] FR-16 当 `VlAnalyzerOptions.IsConfigured=false` 时，使用 `PlaceholderUploadAnalyzer` 返回 `Skipped=true`。
- [x] FR-17 任一图片从 OSS 下载失败时，抛出 `InvalidOperationException`，整体分析失败。
- [x] FR-18 `VlAnalyzerOptions` 暴露 `MaxOutputTokens` 配置项（默认 4096），由 `BuildRequestBody` 写入 `max_tokens` 字段；该字段对推理型模型为必传，对非推理模型无副作用（实际消耗的 token 远小于 4096）。

## 详细的验收标准（可自动验证）

- AC-FR-01：调用 `AnalyzeAsync("student-1", ["path1", "path2"])` 返回 `AnalysisResult`，`Skipped=false`，`Groups.Count >= 0`。
- AC-FR-02：调用 `AnalyzeAsync("student-1", [])` 返回 `Skipped=true`，`Groups.Count == 0`。
- AC-FR-03：压缩后图片最长边 ≤ 768px，格式为 JPEG。
- AC-FR-04：`LoadImagesAsBase64Async` 返回的每个元素以 `data:image/jpeg;base64,` 开头。
- AC-FR-05：`BuildPrompt(3)` 包含 "3 张图片"、学科列表（1=语文...9=政治）、年级列表（1=小学1年级...12=高中3年级）。
- AC-FR-06：请求体 JSON 包含 `model`、`messages`（含 `role=user`）、`temperature`、`stream=false`、`max_tokens`。
- AC-FR-07：HTTP 请求目标为 `{ApiBaseUrl}/chat/completions`，Authorization 头为 `Bearer {ApiKey}`。
- AC-FR-08：重试次数不超过 `MaxRetries`，每次重试前有 `RetryDelayMs * attempt` 的延迟。
- AC-FR-09：4xx 响应（非 429）立即抛出异常，不进入重试循环。
- AC-FR-10：超时后进入重试循环，最终全部超时则抛出异常。
- AC-FR-11：响应中 `choices` 为空时返回 `Groups` 为空列表，`Skipped=false`。
- AC-FR-12：响应文本中包含 `[...]` JSON 数组时，`TryParseGroups` 返回非 null 列表。
- AC-FR-13：`imageIndices` 中超出 `[0, totalImageCount)` 范围的索引被过滤掉。
- AC-FR-14：`subject` 为 0 或 >9 时回退为 1；`grade` 为 0 或 >12 时回退为 7。
- AC-FR-15：若某分组的 `imageIndices` 与已有分组存在重复索引，重复索引从该分组中移除；若移除后仍有有效索引则保留分组，若所有索引均重复则跳过该分组。
- AC-FR-16：`PlaceholderUploadAnalyzer.AnalyzeAsync` 返回 `Skipped=true`，`Groups` 为空。
- AC-FR-17：OSS 下载第 i 张图片抛异常时，`AnalyzeAsync` 抛出 `InvalidOperationException`，消息包含图片索引和路径。
- AC-FR-18：`BuildRequestBody` 生成的 JSON 含 `"max_tokens": <VlAnalyzerOptions.MaxOutputTokens>`，默认值 4096；可通过配置调整。

## 非功能需求

- **性能**：单张图片压缩 < 100ms；VL API 请求超时由 `RequestTimeoutSeconds` 控制（默认 60s）；9 张图压缩后约 27K 视觉 token。
- **安全**：API 密钥不得记录到日志；日志中不得包含完整图片 Base64 数据；OSS 路径仅在异常上下文中出现。
- **可靠性**：重试机制应对网络抖动和 5xx 服务端错误；4xx 客户端错误（非 429）立即失败避免无效重试。
- **可观测性**：关键错误（API 失败、响应解析失败、图片加载失败）应通过 `ILogger<VlUploadAnalyzer>` 记录。
- **可扩展性**：通过 `IUploadAnalyzer` 接口可替换分析器实现（如切换模型供应商）。
- **VL 请求体 `max_tokens` 必传**：当前可用的 provider（`mimo-v2.5`、`step-3.7-flash`）均为**推理型模型**，会在响应中产生独立的 `reasoning_content` 字段并消耗大量 token。`VlAnalyzerOptions.MaxOutputTokens`（默认 4096）必须写入请求体的 `max_tokens` 字段，否则某些 provider 的默认 max_tokens 不足以让模型在 reasoning 后还输出有效 content，导致 `content=""` + `finish_reason="length"`，被 `TryParseGroups` 拒绝后整个分析失败。`max_tokens=4096` 在实测下覆盖当前两个 provider（mimo、stepfun）的 reasoning + content 总消耗；非推理模型仅消耗数百 token，无副作用。

## 测试策略

- **覆盖率目标**：`VlUploadAnalyzer` 代码行覆盖率 ≥ 80%，分支覆盖率 ≥ 75%。
- **必须测试的错误路径**：OSS 下载失败、API 返回非成功状态码、API 返回空 choices、响应解析失败、索引越界、学科/年级范围外值、重复索引。
- **测试环境要求**：使用 `xUnit + Moq` 进行单元测试；所有外部依赖（OSS、HttpClient、Options、Logger）均可替换。
- **禁止事项**：不得在测试中调用真实 VL API；不得访问真实 OSS；不得依赖时间戳做精确相等断言。
