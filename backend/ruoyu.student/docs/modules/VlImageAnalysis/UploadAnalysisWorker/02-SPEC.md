# UploadAnalysisWorker — 详细需求规格 (SPEC)

## 功能概述和用户故事

**概述**：UploadAnalysisWorker 是一个 BackgroundService 后台服务，负责消费上传分析队列中的记录 ID，调用 VL 分析器分析图片，将分组结果提交到 Mistake 服务创建错题条目，并管理记录状态流转。

**用户故事 1（系统自动处理）**：作为学生上传系统，当图片上传入队后，Worker 自动从队列中取出记录 ID，查询记录详情，调用分析器，提交错题，标记为审核中；若 VL 未配置则直接标记为 UnderReview 等待管理员手动处理。

**用户故事 2（异常隔离）**：作为运维人员，当某条记录的分析或错题提交失败时，该记录被标记为 Failed，但不影响队列中其他记录的正常处理。

## 功能要求清单（可独立测试）

- [x] FR-01 能作为 BackgroundService 在后台持续运行，从 `IUploadAnalysisQueue` 消费记录 ID。
- [x] FR-02 启动时调用 `RecoverPendingRecordsAsync`，将 Processing 状态的残留记录重置为 Pending，将 Pending 状态的记录重新入队。
- [x] FR-03 处理每条记录前，先查询记录并检查状态是否为 Pending，非 Pending 状态跳过。
- [x] FR-04 将记录状态标记为 Processing 并持久化，遇到 `DbUpdateConcurrencyException` 时跳过该记录。
- [x] FR-05 当 `VlAnalyzerOptions.IsConfigured=false` 时，直接标记为 UnderReview，不调用分析器。
- [x] FR-06 当记录无图片（`ImagePaths` 为空或 null）时，直接标记为 UnderReview。
- [x] FR-07 调用 `IUploadAnalyzer.AnalyzeAsync` 进行分析，分析结果 `Skipped=true` 时标记为 UnderReview。
- [x] FR-08 分析成功且有分组时，逐组调用 `IMistakeSubmitter.SubmitMistakeUploadAsync` 提交错题。
- [x] FR-09 Mistake 提交失败时记录错误日志，但不影响记录标记为 UnderReview。
- [x] FR-10 分析过程抛出异常时，标记记录为 Failed。
- [x] FR-11 标记 UnderReview/Failed 时使用乐观重试（最多 3 次），处理 `DbUpdateConcurrencyException`。
- [x] FR-12 单条记录处理异常被外层 try/catch 捕获，不影响后续记录处理。
- [x] FR-13 Worker 仅在 PostgreSQL 环境中通过 DI 注册启用。

## 详细的验收标准（可自动验证）

- AC-FR-01：Worker 启动后进入循环，调用 `_queue.DequeueAsync` 等待新记录 ID。
- AC-FR-02：启动时查询 Processing 状态记录并重置为 Pending，查询 Pending 状态记录并入队；异常时记录 Error 日志但不中断启动。
- AC-FR-03：`ProcessRecordAsync` 中查询记录，若 `record.Status != Pending` 则跳过并记录 Debug 日志。
- AC-FR-04：标记 Processing 后调用 `SaveChangesAsync`，若抛出 `DbUpdateConcurrencyException` 则跳过该记录。
- AC-FR-05：`IsConfigured=false` 时，记录 Info 日志 "VL not configured"，标记为 UnderReview。
- AC-FR-06：`ImagePaths` 为空或 null 时，标记为 UnderReview。
- AC-FR-07：`AnalyzeAsync` 返回 `Skipped=true` 时，标记为 UnderReview。
- AC-FR-08：对每个分组，根据 `ImageIndices` 从 `record.ImagePaths` 中选取对应路径，调用 `SubmitMistakeUploadAsync`。
- AC-FR-09：`SubmitMistakeUploadAsync` 抛出异常时，记录 Error 日志，继续处理下一个分组，最终仍标记为 UnderReview。
- AC-FR-10：`AnalyzeAsync` 抛出异常时，调用 `MarkFailedAsync` 标记为 Failed。
- AC-FR-11：`MarkUnderReviewAsync`/`MarkFailedAsync` 最多重试 3 次，每次重新读取记录并更新。
- AC-FR-12：`ProcessRecordAsync` 外层 try/catch 捕获所有异常，记录 Error 日志 "[Worker] UNCAUGHT"。
- AC-FR-13：`Program.cs` 中 `if (isPostgreSql)` 条件下才注册 Worker 和相关服务。

## 非功能需求

- **性能**：顺序处理队列，避免数据库并发冲突；空闲时等待，不消耗 CPU。
- **安全**：Worker 运行在受信任的服务端环境；调用 Mistake 服务使用内部 gRPC 通道；VL API 密钥通过配置管理。
- **可靠性**：单条记录失败不影响其他记录；启动恢复机制补偿进程重启后的队列丢失；乐观并发控制防止多实例冲突。
- **可观测性**：关键操作（标记 Processing、分析完成、错题提交、标记 UnderReview/Failed）均有日志记录。
- **幂等性**：`MarkUnderReviewAsync` 在记录已为 UnderReview 时直接返回；`MarkFailedAsync` 在记录不存在时直接返回。

## 测试策略

- **覆盖率目标**：`UploadAnalysisWorker` 代码行覆盖率 ≥ 80%，分支覆盖率 ≥ 75%。
- **必须测试的错误路径**：分析器跳过、分析器抛异常、Mistake 提交失败、记录状态非 Pending、记录不存在、乐观并发冲突、VL 未配置、图片路径为空。
- **测试环境要求**：使用 `xUnit + Moq` 进行单元测试；使用测试基类 `TestBase` 提供真实 EF Core 测试数据库上下文。
- **禁止事项**：不得在测试中调用真实 VL API；不得访问真实 Mistake gRPC 服务；不得依赖时间戳做精确相等断言。
