# 错题与题库服务架构待解决问题清单

经过对现有代码库的全面审核，`Mistake` 和 `QuestionBank` 服务的核心数据库表已经成功完成了垂直拆表（Vertical Split），且完全剥离了错题服务中冗余的长文本字段。

目前代码库中**真正的架构隐患与技术债**集中在以下几点：

## 1. 分布式文件管理的事务一致性问题 (严重)
- **问题描述**：在目前的架构中，业务数据存放在关系型数据库（PostgreSQL），而图片文件存放在对象存储（MinIO）。两者的操作没有实现事务一致性保障。
- **具体表现**：
  - **脏数据残留**：在 `MistakeDomainService.UploadMistakeAsync` 中，系统先调用 `_ossService.UploadAsync` 上传了图片，然后再调用 `_unitOfWork.SaveChangesAsync()`。如果数据库保存失败（如字段超长、网络抖动），上传到 MinIO 的图片将永远成为无法追踪的“孤儿文件”，长期占用存储空间。
  - **误删风险**：在 `DeleteMistakeAsync` 和 `UpdateMistakeAsync` 中，系统先调用了 `_ossService.DeleteManyAsync` 删除图片，然后再保存数据库。如果数据库删除失败回滚，会导致记录还在，但对应的物理图片已经永久丢失（404）。
  - **QuestionBank 漏删**：`QuestionService.DeleteAsync` 目前仅删除了数据库记录，**完全没有**清理关联的 MinIO 图片。
- **Action Item**：
  - **短期修复**：调整执行顺序，对于“删除操作”，必须等数据库 `SaveChanges` 成功后再异步清理 OSS 文件；对于“新增操作”，如果 `SaveChanges` 失败，在 `catch` 块中捕获异常并补偿删除刚上传的 OSS 文件。
  - **长期架构**：引入“发件箱模式 (Outbox Pattern)”或后台定时清理任务（通过比对 OSS 文件与 DB 记录）来彻底解决孤儿文件问题。

## 2. API 分页设计漏洞与性能隐患
- **问题描述**：服务在对外提供列表查询接口时，缺乏严格的自我保护机制和高效的查询策略。
- **具体表现**：
  - **缺失分页硬上限 (Hard Limit)**：在 `QuestionService.SearchAsync` 等接口中，虽然有默认的 `size=10`，但**没有设置最大上限拦截**。恶意或错误的客户端如果传递 `size=100000`，将直接导致数据库 OOM 或宽带打满。
  - **搜索性能瓶颈 (N+1与子查询)**：`QuestionService.SearchAsync` 在进行关键字搜索时，采用的是先在 `QuestionContent` 表 `Contains` 查出 ID 集合，然后再用 `In` 子查询去查主表。当题库内容极大时，这种非全文检索（FTS）的字符串匹配和子查询会导致严重的性能衰退。
- **Action Item**：
  - **强制分页保护**：在所有服务的查询入口（如 DTO Validator 或 Service 首行）强制增加 `size = Math.Min(size, 100)` 的硬限。
  - **搜索优化**：对于题库的文本搜索，建议后续引入 Elasticsearch，或至少在 PostgreSQL 中建立 `GIN` 索引以支持高效的全文检索，替代低效的 `Contains`。

## 3. 实体模型 (Entity) 的约束与序列化开销
- **问题描述**：Entity 类的定义过于宽泛，缺少必要的数据库级约束，且部分映射属性存在性能陷阱。
- **具体表现**：
  - **缺乏长度约束**：`MistakeEntity` 和 `Question` 中的关键外键关联字段（如 `StudentId`, `UserId` 等 `string` 类型）均未配置 `[MaxLength(36)]`。这会导致 EF Core 默认生成 `text` 或 `nvarchar(max)` 类型的列，严重影响索引效率。
  - **JSON 序列化开销**：在 `Question.cs` 中，`PicturePathList` 被设计为一个 `[NotMapped]` 的属性，其 `get` 访问器每次被调用时都会执行 `JsonSerializer.Deserialize`。在列表查询并映射为 DTO 时，循环中高频触发反序列化会产生不必要的 CPU 开销和内存分配（GC 压力）。
- **Action Item**：
  - 为所有 `string` 类型的标识符字段补充 `[MaxLength]` 约束。
  - **优化 JSON 处理**：使用 EF Core 8 的 `HasConversion` 将 JSON 字符串直接映射为强类型集合，由底层框架统一、高效地处理转换，而不是在 Getter 中反复执行。

## 4. 跨服务调用的主键类型割裂
- **问题描述**：微服务之间的数据关联（主键与外键）在类型设计上出现了不一致。
- **具体表现**：
  - `Mistake` 服务的实体主键使用的是强类型的 `Guid`。
  - `QuestionBank` 服务的实体主键使用的是 `string`（虽然内部赋值也是 Guid 字符串）。
  - 这导致在跨服务传递参数时，需要不断地进行 `Guid.Parse()` 或 `.ToString()` 转换，不仅增加了代码的冗余度，也在序列化和数据库层面造成了隐性的性能损耗。
- **Action Item**：统一全系统的主键策略。建议在微服务架构下统一采用 `string` 作为主键定义（以兼容未来的分布式雪花 ID），或者全盘统一使用强类型的 `Guid`。

## 5. 并发更新控制缺失
- **问题描述**：核心实体缺乏乐观并发控制（Optimistic Concurrency Control）机制。
- **具体表现**：`MistakeEntity` 和 `Question` 实体都没有配置并发令牌（如 `[ConcurrencyCheck]` 或 `RowVersion`）。当多个教师同时编辑同一道题，或者系统自动分析任务与人工审核同时更新同一道错题的状态时，会发生“最后一次写入胜出（Last Write Wins）”的数据无声覆盖问题。
- **Action Item**：为核心实体引入并发控制字段（如 PostgreSQL 的 `xmin` 或标准的 `RowVersion`），确保数据更新的安全性。

