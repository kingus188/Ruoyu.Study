# UploadRecordRevision — 详细需求规格 (SPEC)

## 功能概述和用户故事

**概述**：上传记录修订是学生端在教师退回后修改重传的核心业务能力，覆盖图片追加、图片移除、状态标记（退回/完成/重置）、审核后清理与退回记录创建。本模块依赖 [ImageUploadSubmit](../ImageUploadSubmit/02-SPEC.md) 创建的记录进行后续修订操作。

**用户故事（退回与追加）**：作为学生，当教师把一次上传标记为 `Returned` 后，我能在原记录上删除某些不合格的图片，或者从暂存区追加新图片；当记录被重新追加后，系统会把它重置为 `Pending` 并重入分析队列。

## 功能要求清单（可独立测试）

- [x] FR-01 能向已有记录追加图片（从 staging 路径），追加后状态重置为 `Pending` 并重入分析队列；追加时同样进行同批次与跨批次去重检查。
- [x] FR-02 能按图片索引从记录中移除单张图片；若移除后无剩余图片，则把记录整体删除并清理对应指纹与 OSS 文件。
- [x] FR-03 能按 OSS 路径列表从记录中批量移除图片，移除后若图片为空则删除整条记录。
- [x] FR-04 能把记录标记为 `UnderReview`，不允许在 `Processing` 状态下进行该操作以外的破坏性写入。
- [x] FR-05 能重置记录状态并在目标为 `Pending` 时重新入队分析队列。
- [x] FR-06 能把记录标记为 `Returned` 并更新 `Comments` 与 `ReturnReason`；`Processing` 状态下不能标记退回。
- [x] FR-07 能直接创建状态为 `Returned` 的退回记录（用于数据迁移或管理员补救流程），支持携带 `returnReason` 写入 `ReturnReason` 字段。
- [x] FR-08 能在审核完成后清理空记录：若记录没有剩余图片则删除，否则保留并返回 false。
- [x] FR-09 能旋转图片（0/90/180/270 度），旋转后重新上传、重建指纹、更新记录。

## 详细的验收标准（可自动验证）

- AC-FR-01：`AppendImagesToRecordAsync` 追加图片后 `ImagePaths.Count` 增加，`Status` 被重置为 `Pending`，并触发 `IUploadAnalysisQueue.Enqueue(id)`；追加时若图片重复则返回 `Success=false`。
- AC-FR-02：`RemoveImageFromRecordAsync` 移除最后一张图片时 `RecordDeleted == true`，`RemainingImageCount == 0`，查询该 id 返回 null；移除非最后一张时 `RecordDeleted == false`，计数正确减少。
- AC-FR-03：`RemoveImagesFromRecordAsync` 若移除路径覆盖全部图片，`RecordDeleted == true`；否则返回剩余计数且 OSS 路径被移除。
- AC-FR-04：`MarkUploadRecordUnderReviewAsync` 返回 true 后，再按 id 读取应得到 `Status == (int)UploadStatus.UnderReview`。
- AC-FR-05：`ResetUploadRecordStatusAsync` 把状态重置为 `Pending` 后，应触发一次 `IUploadAnalysisQueue.Enqueue(id)`。
- AC-FR-06：把处于 `Processing` 的记录调用 `MarkUploadRecordAsReturnedAsync` 返回 `false`；非 `Processing` 状态调用返回 `true` 且 `Status` 变为 `Returned`，`Comments` 与入参一致，`ReturnReason` 与入参一致（若提供）。
- AC-FR-07：`CreateReturnedRecordAsync` 返回 `Success == true`，`Record.Status == (int)UploadStatus.Returned`，`Record.ReturnReason` 与入参一致，且指纹表写入对应条数。
- AC-FR-08：`DeleteUploadRecordAfterReviewAsync` 当记录仍有图片时返回 `false` 且保留；无图片或记录不存在返回 `true`。
- AC-FR-09：调用 `RotateUploadImageAsync(id, studentId, 0, 90)` 成功后，图片路径被重新上传、旧指纹被删除、新指纹被写入；非 0/90/180/270 度旋转返回 `false`，越界索引返回 `false`，错误的 studentId 返回 `false`。

## 非功能需求

- **性能**：单条记录状态更新 p99 < 50ms；图片追加/移除操作 p99 < 200ms（含 OSS 操作）。
- **安全**：不得以任何形式将 `studentId` 以外的用户隐私写入日志；图片哈希与 OSS 路径不应在错误信息中完整泄漏。
- **可靠性**：使用 `IUnitOfWork` 事务批量写入 `image_upload_record` 与 `image_fingerprint`，OSS 与数据库操作必须提供回滚路径。
- **可观测性**：关键错误（OSS 失败、指纹写入失败、事务失败）应通过 `ILogger<ImageUploadDomainService>` 记录 `Error` 级别日志。
- **幂等性**：`DeleteUploadRecordAfterReviewAsync`、`MarkUploadRecordUnderReviewAsync` 对同一 id 多次调用应表现为幂等成功。

## 测试策略

- **覆盖率目标**：`ImageUploadDomainService` 中修订相关代码行覆盖率 ≥ 80%，分支覆盖率 ≥ 75%。
- **必须测试的错误路径**：OSS 下载抛异常、记录为 `Processing` 时的所有写操作、非法旋转角度、越界图片索引、错误的 `studentId`。
- **测试环境要求**：使用 `xUnit + Moq` 进行单元测试，使用测试基类 `TestBase` 提供真实 EF Core in-memory/测试数据库上下文；所有外部依赖（OSS、队列、调度、日志、选项）均可替换。
- **禁止事项**：不得在测试中访问真实 OSS；不得写入真实生产数据库；不得依赖时间戳做精确相等断言（应使用时间范围）；不得在测试类中调用 `Task.Wait()`/`.Result`。
