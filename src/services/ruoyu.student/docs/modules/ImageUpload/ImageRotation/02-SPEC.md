# ImageRotation — 规格与功能要求 (SPEC)

## 1. 功能概述

ImageRotation 模块提供一个公开入口：`ImageUploadDomainService.RotateUploadImageAsync(id, studentId, imageIndex, rotation)`。该方法负责：**在已上传记录内对单张图片执行 0°/90°/180°/270° 旋转，并同步更新 OSS 物理文件、`image_upload_record.image_paths` 以及 `image_fingerprint` 表**。

核心约束：
- 旋转仅支持 90 的倍数角度；其他角度返回 false。
- 0° 为"无操作"，直接返回 true。
- 旋转操作对调用方而言是"要么全成功、要么全保留原图"的语义；数据库层面通过一次 `SaveChangesAsync` 原子提交。
- 所有依赖模块（OSS、仓储、UnitOfWork、Logger）通过构造注入，便于单元测试 Mock。

---

## 2. 功能要求清单

以下每条均可作为独立测试用例或验收条目。

### 2.1 参数校验与规范化

- [ ] **REQ-PARAM-01**：`rotation % 360` 后取正值（负数 +360），结果必须是 0 / 90 / 180 / 270，否则返回 `false`。
- [ ] **REQ-PARAM-02**：规范化后 `rotation == 0` → 直接 `return true`；不调用 `_ossService` / `_imageFingerprintRepository` / `_uploadRecordRepository` / `_unitOfWork`。
- [ ] **REQ-PARAM-03**：`imageIndex < 0 || imageIndex >= record.ImagePaths.Count` → 返回 `false`，不抛异常，不修改数据库。
- [ ] **REQ-PARAM-04**：按 `(id, studentId)` 在 `_uploadRecordRepository.GetByIdAndStudentIdAsync` 查无记录 → 返回 `false`。
- [ ] **REQ-PARAM-05**：`studentId` 作为查询条件的强制参数，隐含在 `GetByIdAndStudentIdAsync` 中；不存在跨学生访问可能。

### 2.2 OSS 与图像处理

- [ ] **REQ-OSS-01**：合法路径下调用 `_ossService.DownloadAsync(oldPath)` 下载原图；失败走 `catch`，返回 `false`，记录 `LogError`。
- [ ] **REQ-OSS-02**：使用 `SixLabors.ImageSharp.Image.LoadAsync(stream)` 加载图片；非图片格式或损坏导致异常 → 同上失败路径。
- [ ] **REQ-OSS-03**：`image.Mutate(x => x.Rotate(rotateMode))`，其中 `rotateMode` 由 `rotation` 映射：90→Rotate90, 180→Rotate180, 270→Rotate270。
- [ ] **REQ-OSS-04**：旋转后 `SaveAsJpegAsync(outputStream)` 转为 JPEG byte[]，作为新上传内容。
- [ ] **REQ-OSS-05**：调用 `_ossService.UploadAsync(imageBytes, fileName, "image/jpeg", OssBucket.Uploads, folder)` 上传，获得 `newPath`。
- [ ] **REQ-OSS-06**：当 `newPath != oldPath` 时调用 `_ossService.DeleteAsync(oldPath)` 删除旧文件；异常被 `try/catch` 静默捕获（不记录日志），不影响整体返回 `true`。
- [ ] **REQ-OSS-07**：`folder` 使用 `BuildOssFolder(studentId, id)`，保持与上传路径相同的命名规范 `"{studentId}/{yyyy}/{MM}/{dd}/{recordId}"`。
- [ ] **REQ-OSS-08**：文件名固定为 `$"upload_{imageIndex}.jpg"`，与初始上传时命名一致，便于稳定路径。

### 2.3 指纹（Fingerprint）同步

- [ ] **REQ-FP-01**：在 `SaveChangesAsync` 之前，对 `oldPath` 调用 `_imageFingerprintRepository.RemoveByOssPathAsync(oldPath)`（当 `oldPath` 非空时）。
- [ ] **REQ-FP-02**：以旋转后 `imageBytes` 调用 `ComputeSha256Hash(imageBytes)` 得到 `newHash`，与旧 hash 必然不同（内容不同）。
- [ ] **REQ-FP-03**：构造一条新 `ImageFingerprintModel`，字段：`Id=Guid.NewGuid()`、`Hash=newHash`、`StudentId=studentId`、`UploadRecordId=id`、`ImageIndex=imageIndex`、`OssPath=newPath`、`CreatedAt=DateTimeOffset.UtcNow`。
- [ ] **REQ-FP-04**：通过 `_imageFingerprintRepository.AddRangeAsync(new List<ImageFingerprintModel> { newFingerprint })` 写入新指纹。
- [ ] **REQ-FP-05**：上述"移除旧指纹 + 写入新指纹"与"更新 record"在**一次 `SaveChangesAsync`** 中提交，保证要么全部成功，要么全未生效。

### 2.4 记录（Upload Record）更新

- [ ] **REQ-REC-01**：`record.ImagePaths[imageIndex] = newPath`（原地更新第 `imageIndex` 项）。
- [ ] **REQ-REC-02**：`record.UpdatedAt = DateTimeOffset.UtcNow`。
- [ ] **REQ-REC-03**：调用 `_uploadRecordRepository.UpdateAsync(record)`。
- [ ] **REQ-REC-04**：`record.Status` 不改变；旋转不影响状态机流转。
- [ ] **REQ-REC-05**：`record.Id`、`record.StudentId`、`record.ImagePaths.Count` 保持不变（仅单元素被替换）。

### 2.5 错误与日志

- [ ] **REQ-ERR-01**：`DownloadAsync` / `Image.LoadAsync` / `SaveAsJpegAsync` / `UploadAsync` / `DeleteAsync` 中任一步抛异常 → 进入最外层 `catch(Exception ex)`。
- [ ] **REQ-ERR-02**：异常路径记录 `_logger.LogError(ex, "Failed to rotate image: RecordId={RecordId}, ImageIndex={ImageIndex}", id, imageIndex)`，然后 `return false`。
- [ ] **REQ-ERR-03**：在异常路径中，若已调用 `RemoveByOssPathAsync` 或 `AddRangeAsync` 但尚未 `SaveChangesAsync`，则数据库无残留。
- [ ] **REQ-ERR-04**：旧文件删除（`newPath != oldPath` 分支）失败 → 独立 `try/catch` 静默（不记录日志）；不影响整体返回 `true`。

---

## 3. 详细验收标准（可自动验证）

### 3.1 角度规范化验证

**场景 A：输入 0 → 直接返回 true**
- 给定 `record` 存在、`imageIndex` 合法、`rotation = 0`
- 当调用 `RotateUploadImageAsync`
- 则 `result == true`；`_ossService.DownloadAsync` 未被调用；`_unitOfWork.SaveChangesAsync` 未被调用。

**场景 B：输入 90 / 180 / 270 → 走完整旋转流程**
- 给定 `rotation ∈ {90, 180, 270}`
- 当调用 `RotateUploadImageAsync`
- 则 `DownloadAsync` / `UploadAsync` / `RemoveByOssPathAsync` / `AddRangeAsync` / `UpdateAsync` / `SaveChangesAsync` 各被调用一次。

**场景 C：输入 360 → 规范化后为 0 → 等价场景 A**
- 给定 `rotation = 360`
- 当调用 `RotateUploadImageAsync`
- 则与场景 A 一致：直接 `return true`，无副作用。

**场景 D：输入 -90 → 规范化后为 270 → 走完整旋转流程**
- 给定 `rotation = -90`
- 当调用 `RotateUploadImageAsync`
- 则等效于 `rotation = 270`，走完整旋转流程。

**场景 E：输入 45 / 100 / -30 → 非法 → 返回 false**
- 给定 `rotation ∈ {45, 100, -30}`
- 当调用 `RotateUploadImageAsync`
- 则 `result == false`；任何仓储 / OSS / UnitOfWork 方法未被调用。

### 3.2 记录与索引校验

**场景 F：记录不存在 → 返回 false**
- 给定 `_uploadRecordRepository.GetByIdAndStudentIdAsync(id, studentId)` 返回 `null`
- 当调用 `RotateUploadImageAsync`
- 则 `result == false`；其他依赖无调用。

**场景 G：imageIndex 越界 → 返回 false**
- 给定 record 存在，`record.ImagePaths.Count = 3`，`imageIndex = 5`（或 -1）
- 当调用 `RotateUploadImageAsync`
- 则 `result == false`；其他依赖无调用。

### 3.3 OSS 处理流程

**场景 H：下载失败 → 返回 false，记录 Error 日志**
- 给定 `_ossService.DownloadAsync(oldPath)` 抛 `HttpRequestException`
- 当调用 `RotateUploadImageAsync`
- 则 `result == false`；`_logger.LogError` 被调用；`UploadAsync` / `UpdateAsync` 等后续调用未执行。

**场景 I：Image.LoadAsync 抛异常（非图片文件）→ 返回 false**
- 给定 `Image.LoadAsync` 抛 `SixLabors.ImageSharp.UnknownImageFormatException`
- 当调用 `RotateUploadImageAsync`
- 则 `result == false`；`LogError` 被调用。

**场景 J：上传成功，newPath == oldPath（OSS 路径稳定）→ 不调用 DeleteAsync**
- 给定 `_ossService.UploadAsync` 返回与 `oldPath` 相同的字符串
- 当调用 `RotateUploadImageAsync`
- 则 `_ossService.DeleteAsync` **未**被调用；其他流程正常。

**场景 K：上传成功，newPath != oldPath → 调用 DeleteAsync(oldPath)**
- 给定 `UploadAsync` 返回不同路径
- 当调用 `RotateUploadImageAsync`
- 则 `DeleteAsync(oldPath)` 被调用一次；若 `DeleteAsync` 抛异常，整体仍返回 `true`（异常被静默捕获，不记录日志）。

### 3.4 指纹与记录一致性

**场景 L：旋转前后指纹数不变，hash 变更**
- 预置：该 record 下有 3 条指纹。
- 当调用 `RotateUploadImageAsync(id, studentId, 1, 90)`（旋转第 2 张）
- 则 `RemoveByOssPathAsync(oldPath)` 被调用；`AddRangeAsync` 被调用且传入 1 条；最终该 record 下指纹数仍为 3；被旋转图片的 hash 与旋转前不同。

**场景 M：ImagePaths[imageIndex] 被替换为 newPath，其余不变**
- 当旋转成功后
- 则 `record.ImagePaths[imageIndex] == newPath`；其他索引路径与调用前一致；`record.UpdatedAt` 在调用前后 5 秒内。

**场景 N：SaveChangesAsync 仅被调用一次**
- 成功路径下
- 断言 `_unitOfWork.SaveChangesAsync` 被调用恰好一次（不是零次，也不是多次）。

### 3.5 状态机不干扰

**场景 O：Status 未变更**
- 给定 `record.Status = (int)UploadStatus.Pending`（或其他状态，非 Processing 也允许）
- 旋转成功后
- 则 `record.Status` 保持原值；`UpdateAsync` 传入的 record 与原 record 仅 `ImagePaths[imageIndex]` 和 `UpdatedAt` 有差异。

---

## 4. 非功能需求

### 4.1 性能

| 指标 | 目标 | 备注 |
|------|------|------|
| 单次旋转端到端延迟 | ≤ 3 秒（受 OSS 往返 + 图片大小影响） | 10 MB 以内 JPEG |
| 内存峰值 | O(图片大小)，单张处理，不缓冲多份 | ImageSharp 内部管理 |
| 数据库访问次数 | 1 次 GetByIdAndStudentId + 1 次 RemoveByOssPath + 1 次 AddRange + 1 次 Update + 1 次 SaveChanges | 不做批量优化 |
| 并发安全 | 对同一张图片并发旋转，数据库唯一索引 + 事务兜底 | 不额外加分布式锁 |

### 4.2 安全

- **不暴露 `studentId` 以外的过滤条件**：访问必须通过 `GetByIdAndStudentIdAsync`，天然隔离学生。
- **不记录图片字节**：日志中仅出现 `RecordId`、`ImageIndex`、`oldPath/newPath`（OSS 路径非敏感）。
- **不接受外部算法参数**：hash 算法固定为 SHA256（通过 `ComputeSha256Hash`），旋转算法固定为 ImageSharp。
- **输入 `rotation` 规范化**：避免超大负数 / 超大正数导致的意外分支。

### 4.3 可靠性 / 一致性

- **数据库事务**：`RemoveByOssPathAsync`、`AddRangeAsync`、`UpdateAsync` 三者在一次 `SaveChangesAsync` 中提交；这三个调用顺序在代码中固定。
- **OSS 与数据库不一致的容忍**：若 `DeleteAsync(oldPath)` 失败，数据库层面已完成新旧路径与指纹切换，旧文件成为"僵尸文件"，可由运维工具定期扫描（基于 `image_fingerprint` 中不存在的路径）清理。
- **幂等性**：`rotation == 0` 是显式幂等；`rotation == 90` 执行两次等于 `rotation == 180`，不破坏状态一致性，但两次操作都会产生独立的 hash。

### 4.4 可测试性

- `IOssService`、`IImageFingerprintRepository`、`IImageUploadRecordRepository`、`IUnitOfWork`、`ILogger<ImageUploadDomainService>` 全部通过构造注入，可被 Moq 替代。
- `ComputeSha256Hash` 为 `private static`，对外部不可知，通过公开入口间接验证其输出（新指纹 hash 与旧指纹 hash 不同即可）。
- `BuildOssFolder` 为 `private static`，其输出形式为路径的一部分，可通过新上传文件名断言。
- `RotateMode` 的映射通过输入角度与 `Mutate` 调用间接验证；单元测试中可通过 mock 验证 `Image.LoadAsync` 被调用即可（不对 ImageSharp 内部行为做断言）。

### 4.5 可观测性

- **错误路径**：`LogError(ex, "Failed to rotate image: RecordId={RecordId}, ImageIndex={ImageIndex}", id, imageIndex)` 精确记录失败上下文。
- **旧文件删除失败**：由内联 `try/catch` 静默捕获（当前实现不记录日志，建议补充 Warning 日志）。
- **正常路径**：无 Info 日志（与现有 ImageUploadDomainService 风格一致；若运维需要可后续补充）。

---

## 5. 测试策略

### 5.1 测试层次与覆盖率目标

| 层次 | 目标 | 工具 |
|------|------|------|
| 单元测试 | 覆盖 `RotateUploadImageAsync` 的所有分支（参数校验 × 3，0° 路径，成功路径，3 处异常路径，DeleteAsync 失败路径） → **≥ 90% 分支覆盖** | xUnit + Moq |
| 集成测试 | 真实 `StudentDbContext` + Mock OSS，验证 `image_fingerprint` 表中 hash 被替换、`image_upload_record.image_paths` 被替换、二者一致 | Testcontainers.PostgreSql 或 InMemory |
| E2E（可选） | 上传一张图 → 旋转 90° → 再次下载，断言文件内容与原图旋转 90° 后一致（像素级比对代价大，建议做 hash 对比即可） | 真实 OSS 账号，独立环境 |

### 5.2 必须测试的路径

1. `rotation = 0` → 无副作用返回 true。
2. `rotation = 45` → 非法 → 返回 false，无副作用。
3. `rotation = 360` → 规范化为 0 → 返回 true，无副作用。
4. `rotation = -90` → 规范化为 270 → 走完整流程。
5. `imageIndex = -1` → 返回 false。
6. `imageIndex = record.ImagePaths.Count` → 返回 false。
7. `GetByIdAndStudentIdAsync` 返回 null → 返回 false。
8. 成功路径：断言 `DownloadAsync` / `UploadAsync` / `RemoveByOssPathAsync` / `AddRangeAsync` / `UpdateAsync` / `SaveChangesAsync` 各一次；`record.ImagePaths[imageIndex] == newPath`。
9. `newPath != oldPath` → `DeleteAsync(oldPath)` 被调用。
10. `newPath == oldPath` → `DeleteAsync` **不**被调用。
11. `DownloadAsync` 抛异常 → 返回 false；`LogError` 被调用。
12. `UploadAsync` 抛异常 → 返回 false；`LogError` 被调用；旧指纹**未**被删除（因 `SaveChangesAsync` 未执行）。
13. `DeleteAsync(oldPath)` 抛异常 → 整体返回 true；异常被静默捕获（不记录日志）。

### 5.3 测试环境要求

- 单元测试中 `Image.LoadAsync` 对真实 JPEG byte[] 有效；可构造最小合法 JPEG（1×1 像素）作为 mock `DownloadAsync` 的返回。
- 集成测试中使用 `StudentDbContext`，准备至少一条 `image_upload_record` + 一条对应 `image_fingerprint`。
- 环境隔离：测试用 `studentId` 带前缀，不污染共享环境。

### 5.4 禁止事项

- 禁止在测试中直接调用 `private` 方法（如 `ComputeSha256Hash`、`BuildOssFolder`）；通过公开入口的副作用间接验证其行为。
- 禁止测试依赖"特定执行时间"或"机器时区"；`UpdatedAt` 用区间断言（调用前后 5 秒内）。
- 禁止单元测试使用真实 OSS 账号；`IOssService` 必须被 mock。
