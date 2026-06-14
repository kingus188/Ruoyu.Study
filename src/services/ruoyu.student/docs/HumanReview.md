# HumanReview — ruoyu.student

> 代码审查发现项，按优先级排列。已解决项必须移除。

## P0 — 必须修复

| ID | 问题 | 方案 A | 方案 B | 方案 C | 批复 |
|----|------|--------|--------|--------|------|
| HR-02 | stream.ReadAsync 不保证完整读取，导致 SHA256 哈希错误、去重失效（ImageUploadDomainService.cs:213-214） | (推荐) 封装 ReadFullyAsync 辅助方法，循环读取直到 EOF | 使用 CopyToAsync 写入 MemoryStream 后计算哈希 | 暂不处理，当前文件较小 |
| HR-03 | CreateReturnedRecordAsync 下载失败时用 GUID 伪造哈希，污染指纹数据（ImageUploadDomainService.cs:749-758） | (推荐) 下载失败时标记记录为 Failed 而非伪造哈希，允许后续重试 | 下载失败时跳过指纹记录，仅记录原始路径 | 暂不处理，当前退回场景少 |
| HR-04 | VlUploadAnalyzer 每次重试创建新 HttpClient，违背 IHttpClientFactory 设计（VlUploadAnalyzer.cs:201-202） | (推荐) 注入 IHttpClientFactory，通过 CreateClient() 获取 | 注入单一 HttpClient（非 Dispose 模式） | 暂不处理，重试频率低 |
| HR-05 | GrpcUploadDispatcher 构造函数注入原始 string，健康检查地址硬编码端口映射（GrpcUploadDispatcher.cs:23-37） | (推荐) 改用 Options 模式注入配置类，地址从配置读取 | 通过 IHttpClientFactory 注册命名的 HttpClient | 暂不处理，当前端口映射固定 |

## P1 — 应尽快修复

| ID | 问题 | 方案 A | 方案 B | 方案 C | 批复 |
|----|------|--------|--------|--------|------|
| HR-06 | StudentProfileDomainService.ListAsync N+1 查询（:101-112） | (推荐) 使用 EF Core Include/ThenInclude 预加载关联数据 | 编写原生 SQL JOIN 查询 | 暂不处理，当前数据量小 |
| HR-07 | StudentUserMappingDomainService.GetStudentsByUserIdAsync N×M 查询（:65-83） | (推荐) 批量查询后内存关联，减少 DB 往返 | 使用 EF Core 批量查询 + AsSplitQuery | 暂不处理，当前数据量小 |
| HR-08 | UploadImagesAsync 双重计算哈希（ImageUploadDomainService.cs:86,156） | (推荐) 计算一次哈希后传递，避免重复计算 | 使用流式哈希，边读边算 | 暂不处理，性能影响有限 |
| HR-09 | 多个类型定义在同一文件（UploadStatus、Result 类、IUploadAnalyzer 等） | (推荐) 每个类型拆分到独立文件，遵循 C# 约定 | 按功能分组，每组一个文件 | 暂不处理，不影响功能 |
| HR-10 | 多处中文注释/异常消息，违反编码规范 | (推荐) 统一改为英文，中文仅保留用户可见的 DisplayNames | 保持中文，在规范中允许 gRPC 错误消息使用中文 | 暂不处理，不影响功能 |
| HR-11 | UploadImagesFromStagingAsync 去重失败时删除 staging 文件（ImageUploadDomainService.cs:223,244） | (推荐) 去重失败时保留 staging 文件，标记记录为冲突待处理 | 去重失败时重命名 staging 文件而非删除 | 暂不处理，当前去重冲突少 |
| HR-12 | UploadAnalysisWorker 嵌套 try-catch 结构混乱（:115-286） | (推荐) 重构为扁平化异常处理，使用 Result 模式替代嵌套 catch | 提取各阶段为独立方法，每个方法单一 try-catch | 暂不处理，当前功能可用 |
| HR-13 | GrpcUploadDispatcher 死代码（DispatchToHomeworkAsync/DispatchToMistakeAsync，:69-154） | (推荐) 删除死代码，保留实际使用的分发逻辑 | 标记 Obsolete，后续版本清理 | 暂不处理，不影响运行 |
| HR-14 | appsettings.json 包含 mock 凭据（:14-18） | (推荐) 改用环境变量 + Docker secrets，appsettings 只保留占位符 | 使用 user secrets 存储开发凭据 | 暂不处理，当前仅开发环境 |
| HR-16 | FingerprintCleanupWorker 逐条删除效率低（:120-138） | (推荐) 改为批量删除（DELETE WHERE IN），减少 DB 往返 | 使用 EF Core ExecuteDeleteAsync 批量操作 | 暂不处理，当前清理频率低 |
