# ImageRotation — 上传图片旋转调整

## 一句话概括

允许学生对已上传记录中的单张图片执行 0°/90°/180°/270° 旋转操作，服务端下载原图 → SixLabors.ImageSharp 旋转 → 重新上传覆盖 → 更新指纹与图片路径，保证 OSS 存储、数据库记录、指纹表三者最终一致。

---

## 核心用户故事

### 故事 1：学生旋转误方向的上传图片

**角色**：学生（Student）

**场景**：
> 作为一名学生，当我发现上传到作业/错题记录中的某张图片方向颠倒或侧向旋转时，我应当能够在不删除整份记录的情况下，单独把该图片旋转 90°/180°/270°，使其在审阅时以正确方向显示。

**验收要点**：
- 我可以在"上传记录详情"页面看到每张图片的旋转按钮（90° 顺时针、180°、270°/90° 逆时针）。
- 点击旋转后，UI 短暂显示加载状态，操作完成后图片以新方向刷新。
- 旋转完成后，图片在该记录中的顺序与索引不变，仅内容和存储路径可能变更。
- 旋转 0° 视为"无操作"，直接返回成功，不触发下载/上传。
- 非法角度（如 45°、-60°、380°）被规范化后若不属于 {0, 90, 180, 270}，接口返回失败，不修改任何内容。
- 若 OSS 下载失败或图片损坏，旋转操作返回 false 且保留原图，记录错误日志。

### 故事 2：系统维护图片指纹与路径一致性

**角色**：系统 / 后端服务（Domain Service）

**场景**：
> 作为系统维护者，我需要确保旋转操作不会破坏 `image_fingerprint` 表与 `image_upload_record.image_paths` 的一致性，否则后续去重查询、按路径删除等操作会失败或产生僵尸文件。

**验收要点**：
- 旋转成功后，旧 OSS 路径对应的指纹记录被删除。
- 旋转后新内容计算出新的 SHA256 hash，一条新指纹被写入 `image_fingerprint`，`image_index` 保持不变。
- `image_upload_record.image_paths[imageIndex]` 更新为新路径。
- 以上数据库变更（删除旧指纹、写入新指纹、更新记录）在**同一次 `SaveChangesAsync` 中提交**，避免中间状态。
- 旧 OSS 物理文件如果路径不同，会在事务外被删除；删除失败被静默捕获（不记录日志），不回滚数据库事务。

---

## 关键验收条件摘要（可验证）

1. **角度规范化**：输入 `rotation` 经过 `% 360` + 负数补正后，必须是 `0 / 90 / 180 / 270`；非法值（如 45°、-90° 变成 270° 为合法；45° 为非法）直接返回 `false`。
2. **0° 为幂等**：`rotation == 0` 时不下载、不上传、不改数据库，直接 `return true`。
3. **索引边界检查**：`imageIndex < 0 || >= record.ImagePaths.Count` 返回 `false`，不抛异常。
4. **记录存在性检查**：按 `(id, studentId)` 找不到记录返回 `false`。
5. **OSS 下载 → 旋转 → 重新上传**：成功路径必须依次经过 `_ossService.DownloadAsync` → `Image.LoadAsync` → `Mutate(x => x.Rotate(...))` → `SaveAsJpegAsync` → `_ossService.UploadAsync`。
6. **指纹一致性**：旧路径调用 `RemoveByOssPathAsync(oldPath)`，新路径 `ComputeSha256Hash(newBytes)` 后 `AddRangeAsync([newFingerprint])`。
7. **记录更新**：`record.ImagePaths[imageIndex] = newPath`，`record.UpdatedAt = DateTimeOffset.UtcNow`，`UpdateAsync(record)`。
8. **事务边界**：上述数据库操作在一次 `_unitOfWork.SaveChangesAsync()` 中提交。
9. **旧文件清理**：当 `newPath != oldPath` 时尝试 `_ossService.DeleteAsync(oldPath)`，失败被静默捕获（不记录日志），不影响整体结果。
10. **异常回滚语义**：方法内任何步骤抛异常 → `catch` 记录 `Error` 日志 → `return false`；数据库变更尚未 `SaveChangesAsync` 不会落库，已上传的临时文件由调用方不感知（因最终返回 false，UI 不会展示新路径）。

---

## 范围外（Out of Scope）

以下事项**不在本模块职责范围内**，由其他模块/服务承担：

- **任意角度旋转**（非 90 的倍数）：不支持。
- **图片裁剪 / 缩放 / 滤镜**：不涉及。
- **批量旋转**：不支持一次旋转多张，单次 `RotateUploadImageAsync` 仅处理一张。
- **EXIF Orientation 自动识别**：不读取 EXIF；调用方显式传入 `rotation` 参数。
- **旋转历史记录 / 版本回退**：不保留旧版本图片与旧指纹变更历史。
- **并发冲突锁**：不单独加分布式锁，依赖数据库事务 + `SaveChangesAsync` 原子性兜底。
- **跨学生操作**：`studentId` 作为 `GetByIdAndStudentIdAsync` 的强制过滤条件，天然隔离。
- **URL 签名 / CDN 缓存刷新**：OSS 路径变化后的缓存失效不在本模块处理。
- **PDF / 非图片文件旋转**：仅处理可被 `SixLabors.ImageSharp` 加载的图片文件。

---

## 文档索引

| 文档 | 路径 | 说明 |
|------|------|------|
| **功能说明**（本文件） | `docs/modules/ImageUpload/ImageRotation/01-FEATURE.md` | 功能概述、用户故事、验收要点、范围外说明 |
| **规格与功能要求** | [02-SPEC.md](./02-SPEC.md) | 功能清单、详细验收标准、非功能需求、测试策略 |
| **架构与设计** | [03-DESIGN.md](./03-DESIGN.md) | 目录结构、接口签名、数据流、错误处理、外部依赖 |
| **任务与验证** | [04-TASKS.md](./04-TASKS.md) | 代码审查任务列表与每条的自动化验证命令 |
| **测试计划** | [05-TESTS.md](./05-TESTS.md) | 单元测试 / 集成测试 / 边界测试场景与断言 |
| **规范约定** | [06-CONVENTIONS.md](./06-CONVENTIONS.md) | 命名、日志、错误消息、测试工具、代码风格 |
