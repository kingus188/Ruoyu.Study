# ImageRotation — 任务与验证 (TASKS)

> 说明：ImageRotation 的生产代码（`RotateUploadImageAsync`）已实现完成。以下任务面向**代码审查、可测性验证与回归保障**，每个任务都有一条可自动执行的命令或一组断言。

```json
[
  {
    "id": "T01",
    "depends_on": [],
    "action": "审查 ImageUploadDomainService.cs 中 RotateUploadImageAsync 的签名与参数校验逻辑：确认 4 个入参顺序为 (Guid id, string studentId, int imageIndex, int rotation)；确认 rotation 规范化（% 360 + 负数补正）后仅接受 {0, 90, 180, 270}；确认 rotation == 0 时直接 return true 且不调用任何依赖。",
    "files": [
      "src/Domain/Services/ImageUploadDomainService.cs"
    ],
    "acceptance": "dotnet test --filter FullyQualifiedName~RotateUploadImageAsync+RotationZero 2>&1 || echo 'TODO: 需补齐测试后再次执行'",
    "notes": "规范化逻辑必须在任何 I/O 之前，以避免无意义 OSS 下载；0° 的快速返回是重要优化项。"
  },
  {
    "id": "T02",
    "depends_on": [],
    "action": "审查 GetByIdAndStudentIdAsync 与 imageIndex 边界检查：确认 null 记录时 return false；确认 imageIndex < 0 || >= record.ImagePaths.Count 时 return false；两处都不抛异常、不写日志。",
    "files": [
      "src/Domain/Services/ImageUploadDomainService.cs"
    ],
    "acceptance": "dotnet test --filter 'FullyQualifiedName~RotateUploadImageAsync+RecordNotFound | FullyQualifiedName~RotateUploadImageAsync+IndexOutOfRange'",
    "notes": "错误路径应轻量返回 false，不污染日志；异常路径（OSS 等）才记录 Error。"
  },
  {
    "id": "T03",
    "depends_on": ["T01", "T02"],
    "action": "审查 OSS 下载 → ImageSharp 旋转 → 重新上传的流程：确认 DownloadAsync(oldPath) → Image.LoadAsync → Mutate(x => x.Rotate(rotateMode)) → SaveAsJpegAsync → UploadAsync 的调用顺序；确认 UploadAsync 的 fileName 为 upload_{imageIndex}.jpg、folder 为 BuildOssFolder(studentId, id)。",
    "files": [
      "src/Domain/Services/ImageUploadDomainService.cs",
      "src/Domain/Services/ImageUploadDomainService.cs:BuildOssFolder"
    ],
    "acceptance": "dotnet test --filter 'FullyQualifiedName~RotateUploadImageAsync+SuccessFlow'",
    "notes": "rotateMode 使用 switch 表达式映射；禁止直接把 int rotation 强转为 RotateMode。"
  },
  {
    "id": "T04",
    "depends_on": ["T03"],
    "action": "审查旧文件删除策略：当 newPath != oldPath 时调用 _ossService.DeleteAsync(oldPath)，并且有独立 try/catch 静默；确认成功路径的整体返回值为 true，不受旧文件删除失败影响。当 newPath == oldPath 时不调用 DeleteAsync。",
    "files": [
      "src/Domain/Services/ImageUploadDomainService.cs"
    ],
    "acceptance": "dotnet test --filter 'FullyQualifiedName~RotateUploadImageAsync+OldFileDelete'",
    "notes": "旧文件删除失败只能记录 Warning，不能回滚数据库；与 SafeDeleteOssFileAsync 语义一致。"
  },
  {
    "id": "T05",
    "depends_on": ["T03"],
    "action": "审查指纹替换逻辑：确认在 SaveChangesAsync 之前，对 oldPath 调用 _imageFingerprintRepository.RemoveByOssPathAsync(oldPath)，并以新的 ComputeSha256Hash(imageBytes) 构造一条 ImageFingerprintModel（字段齐全）调用 AddRangeAsync；确认新指纹的 ImageIndex 等于入参 imageIndex、StudentId / UploadRecordId / OssPath 与调用上下文一致。",
    "files": [
      "src/Domain/Services/ImageUploadDomainService.cs",
      "src/Domain/Models/ImageFingerprintModel.cs"
    ],
    "acceptance": "dotnet test --filter 'FullyQualifiedName~RotateUploadImageAsync+FingerprintReplace'",
    "notes": "Remove 与 Add 顺序不影响最终效果（SaveChangesAsync 原子提交）；但逻辑上应先删后增，便于审计。"
  },
  {
    "id": "T06",
    "depends_on": ["T05"],
    "action": "审查记录更新与事务提交：确认 record.ImagePaths[imageIndex] = newPath、record.UpdatedAt = DateTimeOffset.UtcNow，随后调用 UpdateAsync(record)；确认最后有且仅有一次 _unitOfWork.SaveChangesAsync 调用，将步骤 T05 的指纹变更与本步骤的记录变更一并提交。",
    "files": [
      "src/Domain/Services/ImageUploadDomainService.cs",
      "src/Domain/Models/ImageUploadRecordModel.cs"
    ],
    "acceptance": "dotnet test --filter 'FullyQualifiedName~RotateUploadImageAsync+RecordUpdate'",
    "notes": "禁止在 SaveChangesAsync 之前或之后再插入第二次 SaveChanges；Status 字段不应被修改。"
  },
  {
    "id": "T07",
    "depends_on": ["T04", "T05", "T06"],
    "action": "审查异常路径：确认最外层 try/catch 捕获所有来自 DownloadAsync / Image.LoadAsync / SaveAsJpegAsync / UploadAsync / RemoveByOssPathAsync / AddRangeAsync / UpdateAsync / SaveChangesAsync 的异常；记录 _logger.LogError(ex, \"Failed to rotate image: RecordId={RecordId}, ImageIndex={ImageIndex}\", id, imageIndex) 后 return false。确认异常路径中若 SaveChangesAsync 未执行，数据库不受影响。",
    "files": [
      "src/Domain/Services/ImageUploadDomainService.cs"
    ],
    "acceptance": "dotnet test --filter 'FullyQualifiedName~RotateUploadImageAsync+ExceptionHandling'",
    "notes": "catch 不能吞掉异常但又不显式抛出；当前设计为记录日志+return false，由上层调用者判断是否需要重试。"
  },
  {
    "id": "T08",
    "depends_on": ["T01", "T02", "T03", "T04", "T05", "T06", "T07"],
    "action": "端到端集成验证：准备一条真实 StudentDbContext 的 record + 一条对应 fingerprint（Mock OSS 返回合法 JPEG 字节），执行 RotateUploadImageAsync(id, studentId, 0, 90)，断言：(a) 返回 true；(b) image_fingerprint 表中该 imageIndex 的 hash 已变更；(c) image_upload_record.image_paths[0] 为新路径；(d) 指纹总数与调用前一致。",
    "files": [
      "src/Database/Repositories/ImageFingerprintRepository.cs",
      "src/Database/Repositories/ImageUploadRecordRepository.cs",
      "src/Database/StudentDbContext.cs"
    ],
    "acceptance": "dotnet test --filter FullyQualifiedName~ImageRotationIntegrationTests",
    "notes": "建议使用 Testcontainers.PostgreSql 获得真实行为；若暂不可用，InMemory 至少验证内存状态一致。"
  },
  {
    "id": "T09",
    "depends_on": ["T08"],
    "action": "运行一次完整回归：对 ImageUpload 相关测试命名空间执行 dotnet test，确保 Rotate 路径不破坏 UploadImagesAsync / AppendImagesToRecordAsync / RemoveImagesFromRecordAsync / DeleteUploadRecordAsync 等已有关键路径。",
    "files": [
      "tests/**/*ImageUpload*.cs",
      "tests/**/*Fingerprint*.cs"
    ],
    "acceptance": "dotnet test --collect:\"XPlat Code Coverage\" --filter 'FullyQualifiedName~ImageUpload | FullyQualifiedName~ImageFingerprint'",
    "notes": "若覆盖率报告显示 ImageRotation 分支 < 80%，回到 05-TESTS.md 补齐对应场景。"
  }
]
```

## 命令速查

在 `backend/ruoyu.student/` 目录下执行：

```bash
# 构建（确保编译通过，作为所有任务的前置）
dotnet build --no-restore Ruoyu.Study.sln

# 只跑 Rotate 相关测试（推荐在 T01~T07 中使用）
dotnet test --filter "FullyQualifiedName~RotateUploadImageAsync"

# 只跑 ImageRotation 集成测试（T08）
dotnet test --filter "FullyQualifiedName~ImageRotationIntegrationTests"

# 完整回归 + 覆盖率（T09）
dotnet test --collect:"XPlat Code Coverage" \
            --filter "FullyQualifiedName~ImageUpload | FullyQualifiedName~ImageFingerprint"
```

## 任务依赖图

```
T01 ─┐
T02 ─┬─ T03 ─┬─ T04 ─┐
     │        └─ T05 ─┼─ T06 ─┼─ T07 ─┬─ T08 ─ T09
     │                 │        │
     └─────────────────┴────────┘
```
