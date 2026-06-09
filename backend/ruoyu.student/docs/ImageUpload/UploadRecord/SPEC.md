# UploadRecord — 详细需求规格 (SPEC)

## 功能概述和用户故事

**概述**：上传记录管理是学生端图片上传的核心业务能力，覆盖记录的创建、追加、查询、删除、状态流转、图片移除与去重校验。本模块是领域服务层的核心组件，其下依赖仓储接口与通用的 OSS/队列/指纹模块。

**用户故事 1（学生上传）**：作为学生，我要把 1–9 张作业图片上传到系统中，系统会自动判断图片是否与我之前上传过的图片相同；若相同则拒绝本次上传并提示重复；否则创建一条状态为 `Pending` 的上传记录，并把图片上传到 OSS、生成指纹入库、入队等待自动分析。

**用户故事 2（退回与追加）**：作为学生，当教师把一次上传标记为 `Returned` 后，我能在原记录上删除某些不合格的图片，或者从暂存区追加新图片；当记录被重新追加后，系统会把它重置为 `Pending` 并重入分析队列。

## 功能要求清单（可独立测试）

- [x] FR-01 能创建上传记录，生成唯一 `Guid`，写入 `image_upload_record` 表。
- [x] FR-02 能基于 SHA-256 对同批次上传图片进行去重检查，遇到重复立即失败并返回 `Duplicates` 列表。
- [x] FR-03 能基于 SHA-256 对已入库记录做跨批次去重检查，遇到与已有记录碰撞返回重复项信息（记录 ID、图片索引、时间）。
- [x] FR-04 能把图片上传到 OSS 并获得访问路径；当上传过程中出现异常，必须回滚数据库事务并尝试删除已上传的 OSS 文件。
- [x] FR-05 能基于 staging OSS 路径创建记录，上传时会从 staging 下载内容计算哈希、再把 staging 复制到最终目录，清理 staging。
- [x] FR-06 能把记录标记为 `Completed`，不允许在 `Processing` 状态下进行该操作以外的破坏性写入。
- [x] FR-07 能重置记录状态并在目标为 `Pending` 时重新入队分析队列。
- [x] FR-08 能把记录标记为 `Returned` 并更新 `Comments`；`Processing` 状态下不能标记退回。
- [x] FR-09 能直接创建状态为 `Returned` 的退回记录（用于数据迁移或管理员补救流程）。
- [x] FR-10 能按图片索引从记录中移除单张图片；若移除后无剩余图片，则把记录整体删除并清理对应指纹与 OSS 文件。
- [x] FR-11 能按 OSS 路径列表从记录中批量移除图片，移除后若图片为空则删除整条记录。
- [x] FR-12 能按 `id + studentId` 查询单条记录（跨学生不可访问）。
- [x] FR-13 能按学生、状态、分页参数查询记录列表，结果按创建时间倒序，每页最大 100 条，参数为 0 或负数时回退到默认值（page=1、pageSize=10）。
- [x] FR-14 能删除上传记录，状态为 `Processing` 时拒绝删除。
- [x] FR-15 能在审核完成后清理空记录：若记录没有剩余图片则删除，否则保留并返回 false。
- [x] FR-16 能按 `hash + studentId` 查询图片是否已存在于历史记录中，返回按输入顺序排列的存在性结果列表。
- [x] FR-17 能旋转图片（0/90/180/270 度），旋转后重新上传、重建指纹、更新记录。

## 详细的验收标准（可自动验证）

- AC-FR-01：调用 `UploadImagesAsync` 后，数据库中应插入一条记录，`Id != Guid.Empty`，`Status == (int)UploadStatus.Pending`，`CreatedAt` 接近当前时间（误差 < 5s），`ImagePaths.Count == images.Count`，指纹表应写入对应条数。
- AC-FR-02：同批次传入两张相同字节的图片，`Success == false`，`Duplicates.Count >= 1`，且 `Duplicates[i].UploadRecordId == Guid.Empty`，数据库不应写入任何记录。
- AC-FR-03：先上传一批图片，再用相同字节再次上传时，第二次返回 `Success == false`，`Duplicates` 中 `UploadRecordId != Guid.Empty`。
- AC-FR-04：当 OSS 在第 k 张图片上传抛异常时，方法抛出异常；前 k-1 张已上传的 OSS 文件应触发 `DeleteAsync` 调用；数据库不应存在新记录与指纹。
- AC-FR-05：`UploadImagesFromStagingAsync` 完成后，staging 路径应被 `DeleteAsync` 调用，最终路径应与 `BuildOssFolder(studentId, recordId)` 格式匹配。
- AC-FR-06：`MarkUploadRecordCompletedAsync` 返回 true 后，再按 id 读取应得到 `Status == (int)UploadStatus.Completed`。
- AC-FR-07：`ResetUploadRecordStatusAsync` 把状态重置为 `Pending` 后，应触发一次 `IUploadAnalysisQueue.Enqueue(id)`。
- AC-FR-08：把处于 `Processing` 的记录调用 `MarkUploadRecordAsReturnedAsync` 返回 `false`；非 `Processing` 状态调用返回 `true` 且 `Status` 变为 `Returned`，`Comments` 与入参一致。
- AC-FR-09：`CreateReturnedRecordAsync` 返回 `Success == true`，`Record.Status == (int)UploadStatus.Returned`，且指纹表写入对应条数。
- AC-FR-10：`RemoveImageFromRecordAsync` 移除最后一张图片时 `RecordDeleted == true`，`RemainingImageCount == 0`，查询该 id 返回 null；移除非最后一张时 `RecordDeleted == false`，计数正确减少。
- AC-FR-11：`RemoveImagesFromRecordAsync` 若移除路径覆盖全部图片，`RecordDeleted == true`；否则返回剩余计数且 OSS 路径被移除。
- AC-FR-12：用正确的 `id+studentId` 可查询到记录；用错误的 studentId 返回 null。
- AC-FR-13：调用 `GetUploadRecordsAsync` 时，当 `pageSize > 100`，实际分页大小被限制为 100；`page <= 0` 被视为 1；`status > 0` 才参与过滤；结果按 `CreatedAt` 倒序。
- AC-FR-14：`Processing` 状态记录调用 `DeleteUploadRecordAsync` 返回 `false`；其它状态返回 `true` 且数据库中记录消失、指纹被清除、OSS 文件被删除（`deleteOssFiles=true` 时）。
- AC-FR-15：`DeleteUploadRecordAfterReviewAsync` 当记录仍有图片时返回 `false` 且保留；无图片或记录不存在返回 `true`。
- AC-FR-16：`CheckImagesExistAsync` 返回的结果列表长度与入参 hash 列表一致，存在项的 `Exists == true` 且 `UploadRecordId != Guid.Empty`，不存在项 `Exists == false`。
- AC-FR-17：调用 `RotateUploadImageAsync(id, studentId, 0, 90)` 成功后，图片路径被重新上传、旧指纹被删除、新指纹被写入；非 0/90/180/270 度旋转返回 `false`，越界索引返回 `false`，错误的 studentId 返回 `false`。

## 非功能需求

- **性能**：单条记录查询 p99 < 50ms；分页查询（每页 50 条）p99 < 150ms；去重校验哈希计算与 OSS 往返时间应在请求超时 30s 内完成。
- **安全**：不得以任何形式将 `studentId` 以外的用户隐私写入日志；图片哈希与 OSS 路径不应在错误信息中完整泄漏；上传路径应使用 `studentId/YYYY/MM/DD/recordId/` 避免越权覆盖。
- **可靠性**：使用 `IUnitOfWork` 事务批量写入 `image_upload_record` 与 `image_fingerprint`，OSS 与数据库操作必须提供回滚路径。
- **可观测性**：关键错误（OSS 失败、指纹写入失败、事务失败）应通过 `ILogger<ImageUploadDomainService>` 记录 `Error` 级别日志。
- **幂等性**：`DeleteUploadRecordAfterReviewAsync`、`MarkUploadRecordCompletedAsync` 对同一 id 多次调用应表现为幂等成功。

## 测试策略

- **覆盖率目标**：`ImageUploadDomainService` 代码行覆盖率 ≥ 80%，分支覆盖率 ≥ 75%。
- **必须测试的错误路径**：OSS 上传抛异常、OSS 下载抛异常、指纹查询抛异常、记录为 `Processing` 时的所有写操作、非法分页参数、非法旋转角度、越界图片索引、错误的 `studentId`。
- **测试环境要求**：使用 `xUnit + Moq` 进行单元测试，使用测试基类 `TestBase` 提供真实 EF Core in-memory/测试数据库上下文；所有外部依赖（OSS、队列、调度、日志、选项）均可替换。
- **禁止事项**：不得在测试中访问真实 OSS；不得写入真实生产数据库；不得依赖时间戳做精确相等断言（应使用时间范围）；不得在测试类中调用 `Task.Wait()`/`.Result()`。
