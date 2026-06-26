# HumanReview — ruoyu.student

> 代码审查发现项，按优先级排列。已解决项必须移除。

## P0 — 必须修复

### HR-02: stream.ReadAsync 不保证完整读取

- **问题**：ImageUploadDomainService.cs:213-214 使用单次 ReadAsync，不保证读取完整文件，导致 SHA256 哈希错误、去重失效
- **A** (推荐)：封装 ReadFullyAsync 辅助方法，循环读取直到 EOF
- **B**：使用 CopyToAsync 写入 MemoryStream 后计算哈希
- **C**：暂不处理，当前文件较小
- **批复**：

### HR-03: 下载失败时用 GUID 伪造哈希

- **问题**：ImageUploadDomainService.cs:749-758 CreateReturnedRecordAsync 下载失败时用 GUID 伪造哈希值，污染指纹数据
- **A** (推荐)：下载失败时标记记录为 Failed 而非伪造哈希，允许后续重试
- **B**：下载失败时跳过指纹记录，仅记录原始路径
- **C**：暂不处理，当前退回场景少
- **批复**：

### HR-04: VlUploadAnalyzer 每次重试创建新 HttpClient

- **问题**：VlUploadAnalyzer.cs:201-202 每次重试创建新 HttpClient，违背 IHttpClientFactory 设计，可能导致端口耗尽
- **A** (推荐)：注入 IHttpClientFactory，通过 CreateClient() 获取
- **B**：注入单一 HttpClient（非 Dispose 模式）
- **C**：暂不处理，重试频率低
- **批复**：
- **进展**：生产代码已改用 IHttpClientFactory，仅测试代码仍使用 `new HttpClient`

### HR-05: 推理型 VL 模型默认 max_tokens 不够，content 被截断为空

- **问题**：`VlUploadAnalyzer.BuildRequestBody` 当前请求体只包含 `model`、`messages`、`temperature`、`stream`，**未**显式发送 `max_tokens`，依赖 provider 默认值。实际可用 provider（`mimo-v2.5`、`step-3.7-flash`）均为推理型模型，响应中会产生独立的 `reasoning_content` 字段并消耗大量 token。在实测中：stepfun 的 `step-3.7-flash` 当 `max_tokens ≤ 1024` 时，`content` 字段返回空字符串、`finish_reason="length"`。后果：student 服务的错题上传分析（`UploadAnalysisWorker`）走"VL skipped"默认根因，影响下游 Mistake 服务的错题入库根因。
- **A** (推荐)：在 `VlAnalyzerOptions` 增加 `public int MaxOutputTokens { get; set; } = 4096;` 字段，`BuildRequestBody` 显式写入 `max_tokens = _options.MaxOutputTokens`；`appsettings.json` 增加 `"MaxOutputTokens": 4096` 默认值；新增单元测试 `BuildRequestBody_ShouldIncludeMaxTokens` 验证请求体含 `"max_tokens": 4096`。
- **B**：硬编码 `max_tokens = 4096` 到 `BuildRequestBody`，不走配置。
- **C**：暂不处理。当前只有 stepfun 复现，mimo 暂未触发；继续观察。
- **批复**：

## P1 — 应尽快修复

### HR-06: StudentProfileDomainService.ListAsync N+1 查询

- **问题**：StudentProfileDomainService.cs:101-112 循环内逐条查询关联数据
- **A** (推荐)：使用 EF Core Include/ThenInclude 预加载关联数据
- **B**：编写原生 SQL JOIN 查询
- **C**：暂不处理，当前数据量小
- **批复**：

### HR-07: StudentUserMappingDomainService N×M 查询

- **问题**：StudentUserMappingDomainService.cs:65-83 嵌套循环查询导致 N×M 次 DB 往返
- **A** (推荐)：批量查询后内存关联，减少 DB 往返
- **B**：使用 EF Core 批量查询 + AsSplitQuery
- **C**：暂不处理，当前数据量小
- **批复**：

### HR-08: UploadImagesAsync 双重计算哈希

- **问题**：ImageUploadDomainService.cs:86,156 同一文件哈希被计算两次
- **A** (推荐)：计算一次哈希后传递，避免重复计算
- **B**：使用流式哈希，边读边算
- **C**：暂不处理，性能影响有限
- **批复**：

### HR-09: 多个类型定义在同一文件

- **问题**：UploadStatus、Result 类、IUploadAnalyzer 等多个类型定义在同一文件
- **A** (推荐)：每个类型拆分到独立文件，遵循 C# 约定
- **B**：按功能分组，每组一个文件
- **C**：暂不处理，不影响功能
- **批复**：

### HR-10: 多处中文注释/异常消息

- **问题**：ImageUploadDomainService.cs、StudentLearningServiceImpl.cs、DatabaseInitializer.cs 等文件包含中文注释/异常消息，违反编码规范
- **A** (推荐)：统一改为英文，中文仅保留用户可见的 DisplayNames
- **B**：保持中文，在规范中允许 gRPC 错误消息使用中文
- **C**：暂不处理，不影响功能
- **批复**：

### HR-11: 去重失败时删除 staging 文件

- **问题**：ImageUploadDomainService.cs:223,244 UploadImagesFromStagingAsync 去重失败时直接删除 staging 文件，数据丢失
- **A** (推荐)：去重失败时保留 staging 文件，标记记录为冲突待处理
- **B**：去重失败时重命名 staging 文件而非删除
- **C**：暂不处理，当前去重冲突少
- **批复**：

### HR-12: UploadAnalysisWorker 嵌套 try-catch 结构混乱

- **问题**：UploadAnalysisWorker.cs:115-286 嵌套 try-catch 层级过深，逻辑难以追踪
- **A** (推荐)：重构为扁平化异常处理，使用 Result 模式替代嵌套 catch
- **B**：提取各阶段为独立方法，每个方法单一 try-catch
- **C**：暂不处理，当前功能可用
- **批复**：

### HR-14: appsettings.json 包含 mock 凭据

- **问题**：appsettings.json:14-18 包含 mock 凭据默认值
- **A** (推荐)：改用环境变量 + Docker secrets，appsettings 只保留占位符
- **B**：使用 user secrets 存储开发凭据
- **C**：暂不处理，当前仅开发环境
- **批复**：

### HR-16: FingerprintCleanupWorker 逐条删除效率低

- **问题**：FingerprintCleanupWorker.cs:120-138 逐条 DELETE，DB 往返次数多
- **A** (推荐)：改为批量删除（DELETE WHERE IN），减少 DB 往返
- **B**：使用 EF Core ExecuteDeleteAsync 批量操作
- **C**：暂不处理，当前清理频率低
- **批复**：

