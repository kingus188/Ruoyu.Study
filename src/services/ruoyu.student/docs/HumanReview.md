# HumanReview — ruoyu.student

> 代码审查发现项，按优先级排列。已解决项必须移除。

## P0 — 必须修复

### HR-02: stream.ReadAsync 不保证完整读取

- **问题**：ImageUploadDomainService.cs:213-214 使用单次 ReadAsync，不保证读取完整文件，导致 SHA256 哈希错误、去重失效
- **A** (推荐)：封装 ReadFullyAsync 辅助方法，循环读取直到 EOF
- **B**：使用 CopyToAsync 写入 MemoryStream 后计算哈希
- **C**：暂不处理，当前文件较小
- **批复**：B — 已知限制，自动测试避开大文件/大流场景

### HR-03: 下载失败时用 GUID 伪造哈希

- **问题**：ImageUploadDomainService.cs:749-758 CreateReturnedRecordAsync 下载失败时用 GUID 伪造哈希值，污染指纹数据
- **A** (推荐)：下载失败时标记记录为 Failed 而非伪造哈希，允许后续重试
- **B**：下载失败时跳过指纹记录，仅记录原始路径
- **C**：暂不处理，当前退回场景少
- **批复**：B — 已知行为，"哈希存在但文件不存在"属预期，测试时作为已知场景

## P1 — 应尽快修复

### HR-06: StudentProfileDomainService.ListAsync N+1 查询

- **问题**：StudentProfileDomainService.cs:101-112 循环内逐条查询关联数据
- **A** (推荐)：使用 EF Core Include/ThenInclude 预加载关联数据
- **B**：编写原生 SQL JOIN 查询
- **C**：暂不处理，当前数据量小
- **批复**：C — 当前数据量小，N+1 不影响功能正确性

### HR-07: StudentUserMappingDomainService N×M 查询

- **问题**：StudentUserMappingDomainService.cs:65-83 嵌套循环查询导致 N×M 次 DB 往返
- **A** (推荐)：批量查询后内存关联，减少 DB 往返
- **B**：使用 EF Core 批量查询 + AsSplitQuery
- **C**：暂不处理，当前数据量小
- **批复**：C — 当前数据量小，暂不影响

### HR-08: UploadImagesAsync 双重计算哈希

- **问题**：ImageUploadDomainService.cs:86,156 同一文件哈希被计算两次
- **A** (推荐)：计算一次哈希后传递，避免重复计算
- **B**：使用流式哈希，边读边算
- **C**：暂不处理，性能影响有限
- **批复**：C — 性能影响有限

### HR-09: 多个类型定义在同一文件

- **问题**：UploadStatus、Result 类等多个类型定义在同一文件
- **A** (推荐)：每个类型拆分到独立文件，遵循 C# 约定
- **B**：按功能分组，每组一个文件
- **C**：暂不处理，不影响功能
- **批复**：C — 代码卫生类，不影响功能正确性

### HR-10: 多处中文注释/异常消息

- **问题**：ImageUploadDomainService.cs、StudentLearningServiceImpl.cs、DatabaseInitializer.cs 等文件包含中文注释/异常消息，违反编码规范
- **A** (推荐)：统一改为英文，中文仅保留用户可见的 DisplayNames
- **B**：保持中文，在规范中允许 gRPC 错误消息使用中文
- **C**：暂不处理，不影响功能
- **批复**：C — 代码规范类，不影响功能正确性

### HR-11: 去重失败时删除 staging 文件

- **问题**：ImageUploadDomainService.cs:223,244 UploadImagesFromStagingAsync 去重失败时直接删除 staging 文件，数据丢失
- **A** (推荐)：去重失败时保留 staging 文件，标记记录为冲突待处理
- **B**：去重失败时重命名 staging 文件而非删除
- **C**：暂不处理，当前去重冲突少
- **批复**：C — 当前去重冲突场景少

### HR-14: appsettings.json 包含 mock 凭据

- **问题**：appsettings.json:14-18 包含 mock 凭据默认值
- **A** (推荐)：改用环境变量 + Docker secrets，appsettings 只保留占位符
- **B**：使用 user secrets 存储开发凭据
- **C**：暂不处理，当前仅开发环境
- **批复**：C — 测试环境凭据由脚本/环境注入

### HR-16: FingerprintCleanupWorker 逐条删除效率低

- **问题**：FingerprintCleanupWorker.cs:120-138 逐条 DELETE，DB 往返次数多
- **A** (推荐)：改为批量删除（DELETE WHERE IN），减少 DB 往返
- **B**：使用 EF Core ExecuteDeleteAsync 批量操作
- **C**：暂不处理，当前清理频率低
- **批复**：C — 性能类，清理频率低

