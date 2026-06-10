# ImageRotation — 测试计划 (05-TESTS.md)

> 测试工具：**xUnit + Moq**
> 目标：对 `RotateUploadImageAsync` 覆盖全部分支覆盖率 ≥ 90%；核心路径（合法 4 个角度、索引 × 成功 / 异常、旧文件删除、指纹替换）都有独立测试。

---

## 1. 单元测试场景（核心公开入口：`RotateUploadImageAsync`）

### 1.1 参数校验路径

| # | 场景 | Given | When | Then | 验证 SPEC |
|---|------|-------|------|------|------------|
| UT-01 | 记录不存在 | `_uploadRecordRepository.GetByIdAndStudentIdAsync(id, studentId)` 返回 `null` | 调用 `RotateUploadImageAsync(id, studentId, 0, 90)` | 返回 `false`；`_ossService` / `_imageFingerprintRepository` / `_unitOfWork` 上无任何调用 | REQ-PARAM-04 |
| UT-02 | imageIndex = -1 | 存在 record，`record.ImagePaths.Count = 3` | 调用 `imageIndex = -1` | 返回 `false`；无其他调用 | REQ-PARAM-03 |
| UT-03 | imageIndex = record.ImagePaths.Count | 同上 | 调用 `imageIndex = 3` | 返回 `false`；无其他调用 | REQ-PARAM-03 |
| UT-04 | rotation = 45（非法） | 存在 record，索引合法 | 调用 `rotation = 45` | 返回 `false`；无其他调用 | REQ-PARAM-01 |
| UT-05 | rotation = 100（非法） | 同上 | 调用 `rotation = 100` | 返回 `false`；无其他调用 | REQ-PARAM-01 |
| UT-06 | rotation = -30（规范化后 330，非法） | 同上 | 调用 `rotation = -30` | 返回 `false`；无其他调用 | REQ-PARAM-01 |

### 1.2 0° 无操作路径

| # | 场景 | Given | When | Then | 验证 SPEC |
|---|------|-------|------|------|------------|
| UT-11 | rotation = 0 → 直接成功 | 存在 record，索引合法 | 调用 `rotation = 0` | 返回 `true`；`DownloadAsync` / `UpdateAsync` / `RemoveByOssPathAsync` / `SaveChangesAsync` **均未被调用 | REQ-PARAM-02 |
| UT-12 | rotation = 360 → 规范化为 0 | 同上 | 调用 `rotation = 360` | 与 UT-11 相同 | REQ-PARAM-02 |
| UT-13 | rotation = -360 → 规范化为 0 | 同上 | 调用 `rotation = -360` | 与 UT-11 相同 | REQ-PARAM-02 |

### 1.3 合法角度 → 完整成功路径

| # | 场景 | Given | When | Then | 验证 SPEC |
|---|------|-------|------|------|------------|
| UT-21 | rotation = 90，newPath != oldPath | `_ossService.DownloadAsync(oldPath)` 返回合法 JPEG 字节；`UploadAsync` 返回不同于 `oldPath` 的 `newPath` | 调用 `RotateUploadImageAsync(id, studentId, 1, 90)` | 返回 `true`；`DownloadAsync` / `UploadAsync` / `RemoveByOssPathAsync(oldPath)` / `AddRangeAsync`（1 条）/ `UpdateAsync(record)` / `SaveChangesAsync` 各调用一次；`DeleteAsync(oldPath)` 调用一次；`record.ImagePaths[1] == newPath`；`record.UpdatedAt` 在调用前后 5s 内 | REQ-OSS-01~08 / REQ-FP-01~05 / REQ-REC-01~04 |
| UT-22 | rotation = 180 | 同上 | 调用 `rotation = 180` | 与 UT-21 相同 | 同上 |
| UT-23 | rotation = 270 | 同上 | 调用 `rotation = 270` | 与 UT-21 相同 | 同上 |
| UT-24 | rotation = -90 → 规范化为 270 | 同上 | 调用 `rotation = -90` | 与 UT-21 相同 | REQ-PARAM-01, 与 UT-23 行为一致 |
| UT-25 | newPath == oldPath（覆盖原路径） | `UploadAsync` 返回与 `oldPath` 相同字符串 | 调用 `rotation = 90` | 返回 `true`；`DeleteAsync` **未**被调用；其余与 UT-21 相同 | REQ-OSS-06 |
| UT-26 | 新指纹字段校验 | 成功路径下 | 旋转后 | `AddRangeAsync` 传入的 `ImageFingerprintModel` 满足：`StudentId == studentId`、`UploadRecordId == id`、`ImageIndex == imageIndex`、`OssPath == newPath`、`Hash != null && Hash.Length == 64`（小写 hex）、`CreatedAt` 在调用前后 5s 内 | REQ-FP-01, 02, 03 |
| UT-27 | Status 不改变 | `record.Status = (int)UploadStatus.Pending` | 旋转成功后 | `UpdateAsync` 传入 record 的 `Status` 字段与调用前相同 | REQ-REC-04 |
| UT-28 | ImagePaths.Count 不改变 | `record.ImagePaths.Count = N` | 旋转成功后 | 仍为 `N`；仅第 `imageIndex` 项被替换为 `newPath` | REQ-REC-05 |
| UT-29 | SaveChangesAsync 恰好一次 | 成功路径下 | - | `_unitOfWork.SaveChangesAsync` 被调用恰好一次 | REQ-FP-05 |

### 1.4 异常路径

| # | 场景 | Given | When | Then | 验证 SPEC |
|---|------|-------|------|------|------------|
| UT-41 | DownloadAsync 抛异常 | `_ossService.DownloadAsync(oldPath)` 抛 `HttpRequestException` | 调用 | 返回 `false`；`LogError` 被调用；`UploadAsync` / `UpdateAsync` 等后续未被调用；数据库未变更 | REQ-ERR-01, REQ-ERR-02, REQ-ERR-03 |
| UT-42 | Image.LoadAsync 抛异常 | `DownloadAsync` 成功但字节不是合法 JPEG（ImageSharp 抛 `UnknownImageFormatException` | 调用 | 返回 `false`；`LogError` 被调用 | REQ-OSS-02, REQ-ERR-01 |
| UT-43 | UploadAsync 抛异常 | Download + 旋转成功，`UploadAsync` 抛 `IOException` | 调用 | 返回 `false`；`LogError` 被调用；`RemoveByOssPathAsync` 未执行（因 `SaveChangesAsync` 未执行），数据库不变；`oldPath` 对应的旧指纹仍在 | REQ-ERR-01, REQ-ERR-03 |
| UT-44 | SaveChangesAsync 抛异常 | 一切正常，`_unitOfWork.SaveChangesAsync` 抛 `DbUpdateException` | 调用 | 返回 `false`；`LogError` 被调用；`newPath` 对应的 OSS 新文件存在（未被清理；与现有设计决策） | REQ-ERR-01 |
| UT-45 | DeleteAsync(oldPath) 失败但整体仍成功 | `UploadAsync` 返回新路径；`DeleteAsync(oldPath)` 抛异常 | 调用 | 返回 `true`；`LogWarning` 或 `LogError`（按实现）被调用但不抛；数据库仍执行 `SaveChangesAsync` | REQ-OSS-06, REQ-ERR-04 |

---

## 2. 集成测试

目标：在真实 `StudentDbContext`（推荐 Testcontainers.PostgreSql；可选 InMemory）下验证数据一致性。

| # | 场景 | Setup | Action | Assertion | 验证 SPEC |
|---|------|-------|--------|-----------|------------|
| IT-01 | 旋转后指纹 hash 替换 | 写入一条 `ImageUploadRecord` + N 条 `ImageFingerprint`（`image_index ∈ {0..N-1}` | 调用 `RotateUploadImageAsync(record.Id, studentId, 1, 90)` | 查询：(a) `image_upload_record.image_paths[1]` 为新路径；(b) `image_fingerprint` 中 `upload_record_id = record.Id` 下仍有 N 条；(c) `image_index = 1` 的 hash 与旋转前不同 | REQ-FP-01~05 / REQ-REC-01~03 |
| IT-02 | 0° 无副作用 | 同上 | 调用 `rotation = 0` | `image_paths` 无变更；`image_fingerprint` 无变更；`updated_at` 未更新 | REQ-PARAM-02 |
| IT-03 | 并发两次旋转 90° → 等效 180° | 准备 record + 1 条 fingerprint | 连续调用两次 `rotation = 90` | hash 变更两次；最终 `image_paths[0]` 为第二次的 newPath | REQ-OSS-05 / REQ-FP-02 |
| IT-04 | 非法 rotation = 45 → 无变更 | 同上 | 调用 `rotation = 45` | 数据库完全不变；表行数一致 | REQ-PARAM-01 |

---

## 3. 边界 / 异常测试补充

| # | 场景 | Given | When | Then | 验证 SPEC |
|---|------|-------|------|------|------------|
| EX-01 | 极小图片（1×1 JPEG） | Download 返回 ~130 字节 JPEG | 正常流程 | `true`；ImageSharp 无异常 | REQ-OSS-02 |
| EX-02 | 已完成状态为 Processing | `record.Status = Processing` | 调用 | 仍返回 `true`（旋转不检查 Status；若设计上允许对任意状态都能旋转） | 注：当前实现不检查 Status |
| EX-03 | oldPath 为 null / empty | `record.ImagePaths[imageIndex] = "" | 调用 | `DownloadAsync("")` 行为由 IOssService 决定；若其抛异常则走失败路径；`RemoveByOssPathAsync("")` 不被跳过 | REQ-ERR-01 |
| EX-04 | studentId 为空字符串 | `studentId = ""` | 按记录的 `GetByIdAndStudentIdAsync(id, "")` 查不到记录 → `false` | REQ-PARAM-04 |

---

## 4. xUnit + Moq 测试骨架

```csharp
// tests/Unit/ImageUpload/ImageUploadDomainServiceRotationTests.cs

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

public class ImageUploadDomainServiceRotationTests
{
    // ────────────────────────────────────────────
    //  Mock 工厂：每个测试独立一套
    // ────────────────────────────────────────────
    private readonly Mock<IImageUploadRecordRepository> _recordRepo;
    private readonly Mock<IImageFingerprintRepository>  _fpRepo;
    private readonly Mock<IUnitOfWork>                  _uow;
    private readonly Mock<IOssService>                   _oss;
    private readonly Mock<IUploadAnalysisQueue>         _queue;
    private readonly Mock<IUploadDispatcher>            _dispatcher;
    private readonly Mock<ILogger<ImageUploadDomainService>> _logger;
    private readonly ImageUploadDomainService           _sut;

    // 合法 JPEG 的最小字节（1x1 灰度 JPEG；约 133 字节；测试中按需构造）
    private static readonly byte[] ValidJpegBytes = new byte[] { /* 省略，在测试中由小合法 JPEG 字节 */ };

    public ImageUploadDomainServiceRotationTests()
    {
        _recordRepo = new Mock<IImageUploadRecordRepository>();
        _fpRepo     = new Mock<IImageFingerprintRepository>();
        _uow          = new Mock<IUnitOfWork>();
        _oss           = new Mock<IOssService>();
        _queue         = new Mock<IUploadAnalysisQueue>();
        _dispatcher    = new Mock<IUploadDispatcher>();
        _logger        = new Mock<ILogger<ImageUploadDomainService>>();

        var vlOpts = Options.Create(new VlAnalyzerOptions { IsConfigured = false });

        _sut = new ImageUploadDomainService(
            _recordRepo.Object,
            _fpRepo.Object,
            _uow.Object,
            _oss.Object,
            _queue.Object,
            _dispatcher.Object,
            vlOpts,
            _logger.Object);
    }

    // ────────────────────────────────────────────
    //  UT-01: 记录不存在 → false
    // ────────────────────────────────────────────
    [Fact]
    public async Task RotateUploadImageAsync_RecordNotFound_ReturnsFalse()
    {
        var id = Guid.NewGuid();
        _recordRepo.Setup(r => r.GetByIdAndStudentIdAsync(id, "stu-001"))
                    .ReturnsAsync((ImageUploadRecordModel?)null);

        var result = await _sut.RotateUploadImageAsync(id, "stu-001", 0, 90);

        Assert.False(result);
        _oss.Verify(o => o.DownloadAsync(It.IsAny<string>()), Times.Never);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // ────────────────────────────────────────────
    //  UT-03: imageIndex 越界 → false
    // ────────────────────────────────────────────
    [Fact]
    public async Task RotateUploadImageAsync_IndexOutOfRange_ReturnsFalse()
    {
        var record = new ImageUploadRecordModel
        {
            Id = Guid.NewGuid(),
            StudentId = "stu-001",
            ImagePaths = new List<string> { "path0", "path1" }
        };
        _recordRepo.Setup(r => r.GetByIdAndStudentIdAsync(record.Id, "stu-001"))
                    .ReturnsAsync(record);

        var result = await _sut.RotateUploadImageAsync(record.Id, "stu-001", 5, 90);

        Assert.False(result);
        _oss.Verify(o => o.DownloadAsync(It.IsAny<string>()), Times.Never);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // ────────────────────────────────────────────
    //  UT-06: rotation = 45 → false
    // ────────────────────────────────────────────
    [Fact]
    public async Task RotateUploadImageAsync_InvalidRotation_ReturnsFalse()
    {
        var record = new ImageUploadRecordModel
        {
            Id = Guid.NewGuid(),
            StudentId = "stu-001",
            ImagePaths = new List<string> { "path0" }
        };
        _recordRepo.Setup(r => r.GetByIdAndStudentIdAsync(record.Id, "stu-001"))
                    .ReturnsAsync(record);

        var result = await _sut.RotateUploadImageAsync(record.Id, "stu-001", 0, 45);

        Assert.False(result);
        _oss.Verify(o => o.DownloadAsync(It.IsAny<string>()), Times.Never);
    }

    // ────────────────────────────────────────────
    //  UT-11: rotation = 0 → true，无副作用
    // ────────────────────────────────────────────
    [Fact]
    public async Task RotateUploadImageAsync_RotationZero_ReturnsTrueNoOps()
    {
        var record = new ImageUploadRecordModel
        {
            Id = Guid.NewGuid(),
            StudentId = "stu-001",
            ImagePaths = new List<string> { "old/old.jpg" }
        };
        _recordRepo.Setup(r => r.GetByIdAndStudentIdAsync(record.Id, "stu-001"))
                    .ReturnsAsync(record);

        var result = await _sut.RotateUploadImageAsync(record.Id, "stu-001", 0, 0);

        Assert.True(result);
        _oss.Verify(o => o.DownloadAsync(It.IsAny<string>()), Times.Never);
        _oss.Verify(o => o.UploadAsync(It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<OssBucket>(), It.IsAny<string>()), Times.Never);
        _fpRepo.Verify(r => r.RemoveByOssPathAsync(It.IsAny<string>()), Times.Never);
        _fpRepo.Verify(r => r.AddRangeAsync(It.IsAny<List<ImageFingerprintModel>>()), Times.Never);
        _recordRepo.Verify(r => r.UpdateAsync(It.IsAny<ImageUploadRecordModel>()), Times.Never);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // ────────────────────────────────────────────
    //  UT-21: rotation = 90，newPath != oldPath → 完整成功
    // ────────────────────────────────────────────
    [Fact]
    public async Task RotateUploadImageAsync_Rotation90_SuccessWithNewPath()
    {
        // Given
        var recordId = Guid.NewGuid();
        const string studentId = "stu-001";
        const string oldPath = "uploads/stu-001/2025/01/01/" + nameof(recordId) + "/upload_0.jpg";
        const string newPath = "uploads/stu-001/2025/01/01/" + nameof(recordId) + "/upload_0_NEW.jpg";
        const int imageIndex = 0;

        var record = new ImageUploadRecordModel
        {
            Id = recordId,
            StudentId = studentId,
            ImagePaths = new List<string> { oldPath, "other.jpg" }
        };
        _recordRepo.Setup(r => r.GetByIdAndStudentIdAsync(recordId, studentId))
                    .ReturnsAsync(record);

        // OSS: Download → 返回合法 JPEG 流
        _oss.Setup(o => o.DownloadAsync(oldPath))
             .ReturnsAsync(new MemoryStream(ValidJpegBytes));

        // OSS: Upload → 返回 newPath
        _oss.Setup(o => o.UploadAsync(It.IsAny<byte[]>(),
                                        $"upload_{imageIndex}.jpg",
                                        "image/jpeg",
                                        OssBucket.Uploads,
                                        It.IsAny<string>()))
             .ReturnsAsync(newPath);

        // When
        var result = await _sut.RotateUploadImageAsync(recordId, studentId, imageIndex, 90);

        // Then
        Assert.True(result);

        // OSS 调用
        _oss.Verify(o => o.DownloadAsync(oldPath), Times.Once);
        _oss.Verify(o => o.UploadAsync(It.Is<byte[]>(b => b != null && b.Length > 0),
                                         $"upload_{imageIndex}.jpg",
                                         "image/jpeg",
                                         OssBucket.Uploads,
                                         It.IsAny<string>()),
                      Times.Once);
        _oss.Verify(o => o.DeleteAsync(oldPath), Times.Once);

        // 指纹：删除旧 + 新增一条新
        _fpRepo.Verify(r => r.RemoveByOssPathAsync(oldPath), Times.Once);
        _fpRepo.Verify(r => r.AddRangeAsync(
            It.Is<List<ImageFingerprintModel>>(list =>
                list.Count == 1 &&
                list[0].StudentId == studentId &&
                list[0].UploadRecordId == recordId &&
                list[0].ImageIndex == imageIndex &&
                list[0].OssPath == newPath &&
                !string.IsNullOrEmpty(list[0].Hash) && list[0].Hash.Length == 64)),
            Times.Once);

        // 记录：更新
        _recordRepo.Verify(r => r.UpdateAsync(
            It.Is<ImageUploadRecordModel>(m =>
                m.ImagePaths[imageIndex] == newPath &&
                m.ImagePaths.Count == 2 &&
                m.UpdatedAt.HasValue &&
                (DateTimeOffset.UtcNow - m.UpdatedAt.Value).TotalSeconds < 5)),
            Times.Once);

        // 事务：一次 SaveChanges
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // ────────────────────────────────────────────
    //  UT-25: newPath == oldPath → 不删除旧文件
    // ────────────────────────────────────────────
    [Fact]
    public async Task RotateUploadImageAsync_SamePath_NoDelete()
    {
        // Given
        var recordId = Guid.NewGuid();
        const string studentId = "stu-001";
        const string path = "uploads/same.jpg";
        var record = new ImageUploadRecordModel { Id = recordId, StudentId = studentId, ImagePaths = new List<string> { path } };

        _recordRepo.Setup(r => r.GetByIdAndStudentIdAsync(recordId, studentId)).ReturnsAsync(record);
        _oss.Setup(o => o.DownloadAsync(path)).ReturnsAsync(new MemoryStream(ValidJpegBytes));
        _oss.Setup(o => o.UploadAsync(It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<OssBucket>(), It.IsAny<string>())).ReturnsAsync(path);

        // When
        var result = await _sut.RotateUploadImageAsync(recordId, studentId, 0, 90);

        // Then
        Assert.True(result);
        _oss.Verify(o => o.DeleteAsync(It.IsAny<string>()), Times.Never);
    }

    // ────────────────────────────────────────────
    //  UT-41: DownloadAsync 抛异常 → false + Error 日志
    // ────────────────────────────────────────────
    [Fact]
    public async Task RotateUploadImageAsync_DownloadThrows_ReturnsFalseWithLog()
    {
        var recordId = Guid.NewGuid();
        const string studentId = "stu-001";
        const string oldPath = "old.jpg";
        var record = new ImageUploadRecordModel { Id = recordId, StudentId = studentId, ImagePaths = new List<string> { oldPath } };
        _recordRepo.Setup(r => r.GetByIdAndStudentIdAsync(recordId, studentId)).ReturnsAsync(record);
        _oss.Setup(o => o.DownloadAsync(oldPath)).ThrowsAsync(new HttpRequestException("network down"));

        var result = await _sut.RotateUploadImageAsync(recordId, studentId, 0, 90);

        Assert.False(result);
        // 断言 LogError 被调用（用 Moq 的 Verify + 正则表达式即可）
        _logger.Verify(
            l => l.Log<It.IsAny<LogLevel>(),
            It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.AtLeastOnce);
    }
}
```

> 注：上述 `_logger.Verify(...)` 示例为示意；ILogger 的 Moq 断言在实际使用中通常借助 `Mock<ILogger>` 的 `Log` 方法断言，或使用自定义 `LoggerStub` 更易读。

---

## 5. 测试用例编号与 SPEC 条目映射汇总

| 测试编号 | 引用的 SPEC 条目 |
|----------|-------------------|
| UT-01 ~ UT-06 | REQ-PARAM-01 ~ 04 |
| UT-11 ~ UT-13 | REQ-PARAM-02 |
| UT-21 ~ UT-29 | REQ-OSS-01 ~ 08, REQ-FP-01 ~ 05, REQ-REC-01 ~ 05 |
| UT-41 ~ UT-45 | REQ-ERR-01 ~ 04 |
| IT-01 ~ IT-04 | REQ-FP-02 / REQ-REC-03 / REQ-PARAM-01 |
| EX-01 ~ EX-04 | 边界 / 健壮性 |

---

## 6. 运行命令

```bash
cd backend/ruoyu.student

# 仅运行旋转相关单元测试
dotnet test --filter "FullyQualifiedName~RotateUploadImageAsync"

# 仅运行旋转相关集成测试
dotnet test --filter "FullyQualifiedName~ImageRotationIntegrationTests"

# 带覆盖率输出
dotnet test --collect:"XPlat Code Coverage" \
            --filter "FullyQualifiedName~ImageUpload | FullyQualifiedName~ImageFingerprint"
```
