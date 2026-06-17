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

### HR-05: GrpcUploadDispatcher 构造函数注入原始 string

- **问题**：GrpcUploadDispatcher.cs:23-37 构造函数注入原始 string 地址，健康检查地址硬编码端口映射
- **A** (推荐)：改用 Options 模式注入配置类，地址从配置读取
- **B**：通过 IHttpClientFactory 注册命名的 HttpClient
- **C**：暂不处理，当前端口映射固定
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

### HR-13: GrpcUploadDispatcher 死代码

- **问题**：GrpcUploadDispatcher.cs:69-154 DispatchToHomeworkAsync/DispatchToMistakeAsync 未被调用
- **A** (推荐)：删除死代码，保留实际使用的分发逻辑
- **B**：标记 Obsolete，后续版本清理
- **C**：暂不处理，不影响运行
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

### HR-17: VL 未配置时上传记录状态不保存到数据库

- **问题**：ImageUploadDomainService.cs 的 `UploadImagesAsync` (L178-189)、`UploadImagesFromStagingAsync` (L306-317)、`CreateReturnedRecordAsync` (L900-916) 三处，当 VL 分析器未配置时，代码修改 `record.Status = UnderReview` 后直接调用 `SaveChangesAsync`，但 `AddAsync` 创建的是独立的 entity 对象，修改 model 不会同步到 EF Core 跟踪的 entity，导致状态变更不保存。E2E 测试中上传后记录状态永远停留在 Pending(1)，无法进入 UnderReview(3)，后续分配/审核流程全部失败。
- **A** (推荐)：在 else 分支中显式调用 `_uploadRecordRepository.UpdateAsync(record)` 同步 model 到 entity 后再 SaveChangesAsync
- **B**：重构 `AddAsync` 使其返回跟踪的 entity 或建立 model-entity 关联
- **C**：暂不处理（不可行，E2E 测试无法通过）
- **批复**：A（E2E 集成测试验证发现，必须修复才能跑通流程）

### HR-18: MarkUploadRecordAsReturned 错误拒绝 UnderReview 状态

- **问题**：ImageUploadDomainService.cs:639 `MarkUploadRecordAsReturnedAsync` 检查 `record.Status == UnderReview` 时直接返回 false，但设计文档（03-DESIGN.md L34, L43）明确说明只应拒绝 Processing 状态。驳回审核时记录状态正是 UnderReview(3)，导致驳回后上传记录无法标记为 Returned(5)，E2E 测试 02 失败。
- **A** (推荐)：移除 UnderReview 状态检查，只保留 Processing 检查（符合设计文档）
- **B**：允许 UnderReview 转为 Returned，但保留 Processing 检查
- **C**：暂不处理（不可行，驳回流程无法完成）
- **批复**：A（与设计文档一致，E2E 测试验证发现）

### HR-19: RemoveImagesFromRecord 错误拒绝 UnderReview 状态

- **问题**：ImageUploadDomainService.cs:573 `RemoveImagesFromRecordAsync` 检查 `record.Status == UnderReview` 时直接返回失败 "Record is being processed"，但设计文档（02-SPEC.md FR-07、03-DESIGN.md L32, L46）明确说明只应拒绝 Processing 状态。审核通过时 mistake 服务调用 `RemoveImagesFromRecord` 清理图片，此时记录状态正是 UnderReview(3)，导致图片路径无法从上传记录移除、记录无法在图片清空后自动删除，E2E 测试 03 Step 13 失败。
- **A** (推荐)：移除 UnderReview 状态检查，只保留 Processing 检查（符合设计文档）
- **B**：允许 UnderReview 状态下移除图片，但保留 Processing 检查
- **C**：暂不处理（不可行，审核通过后上传记录无法清理）
- **批复**：A（与设计文档一致，E2E 测试验证发现）
