# ImageRotation — 架构与设计 (DESIGN)

## 1. 目录与文件结构

```
src/services/ruoyu.student/
├── docs/modules/ImageUpload/ImageRotation/
│   ├── 01-FEATURE.md
│   ├── 02-SPEC.md
│   ├── 03-DESIGN.md              ← 本文件
│   ├── 04-TASKS.md
│   ├── 05-TESTS.md
│   └── 06-CONVENTIONS.md
│
├── src/
│   ├── Domain/
│   │   ├── Models/
│   │   │   ├── ImageUploadRecordModel.cs     ← 含 ImagePaths / ImageRotations 字段
│   │   │   └── ImageFingerprintModel.cs      ← 指纹模型，Hash / OssPath / ImageIndex
│   │   ├── Repositories/
│   │   │   ├── IImageUploadRecordRepository.cs
│   │   │   └── IImageFingerprintRepository.cs
│   │   └── Services/
│   │       └── ImageUploadDomainService.cs   ← RotateUploadImageAsync 入口
│   │
│   └── Database/
│       ├── Entities/
│       │   ├── ImageUploadRecordEntity.cs
│       │   └── ImageFingerprintEntity.cs
│       ├── Repositories/
│       │   ├── ImageUploadRecordRepository.cs
│       │   └── ImageFingerprintRepository.cs
│       ├── StudentDbContext.cs
│       └── Migrations/
│           └── *AddImageUploadTables*.cs     ← 表结构
│
└── tests/
    └── (ImageUpload/ImageRotation*Tests.cs 等)
```

### 1.1 文件职责（旋转相关）

| 文件 | 职责 |
|------|------|
| `ImageUploadDomainService.cs:RotateUploadImageAsync` | 旋转入口：参数校验 → 下载 → 旋转 → 重新上传 → 更新指纹 → 更新记录 |
| `ImageUploadDomainService.cs:ComputeSha256Hash` | 私有静态：SHA256 计算（与上传路径共用） |
| `ImageUploadDomainService.cs:BuildOssFolder` | 私有静态：生成 OSS 子目录（与上传路径共用） |
| `IImageFingerprintRepository.cs:RemoveByOssPathAsync / AddRangeAsync` | 指纹删除 / 写入接口 |
| `IImageUploadRecordRepository.cs:GetByIdAndStudentIdAsync / UpdateAsync` | 记录查询 / 更新接口 |
| `ImageUploadRecordModel.cs:ImagePaths / ImageRotations` | 记录模型；`ImagePaths[i]` 被替换，`ImageRotations` 当前由上层选择维护 |
| `Ruoyu.Study.Common.Oss.IOssService` | OSS 下载 / 上传 / 删除（外部包，本模块调用） |

---

## 2. 关键接口签名与数据结构

### 2.1 旋转入口

```csharp
// src/Domain/Services/ImageUploadDomainService.cs
public async Task<bool> RotateUploadImageAsync(
    Guid id,             // 上传记录 ID
    string studentId,    // 学生 ID（鉴权 + 过滤）
    int imageIndex,      // 该记录中第几张图片（0-based）
    int rotation)        // 旋转角度；规范化后必须是 0 / 90 / 180 / 270
```

**返回值**：
- `true`：旋转成功（含 `rotation == 0` 的"无操作"成功）。
- `false`：参数非法 / 记录不存在 / 索引越界 / OSS 或图像处理异常。

### 2.2 依赖的仓储接口

```csharp
// src/Domain/Repositories/IImageUploadRecordRepository.cs
public interface IImageUploadRecordRepository
{
    Task<ImageUploadRecordModel?> GetByIdAndStudentIdAsync(Guid id, string studentId);
    Task UpdateAsync(ImageUploadRecordModel model);
    // ... 其他方法与本模块无关
}

// src/Domain/Repositories/IImageFingerprintRepository.cs
public interface IImageFingerprintRepository
{
    Task RemoveByOssPathAsync(string ossPath);
    Task AddRangeAsync(List<ImageFingerprintModel> models);
    // ... 其他方法与本模块无关
}

// src/Domain/IUnitOfWork.cs
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
```

### 2.3 模型字段（相关部分）

```csharp
// src/Domain/Models/ImageUploadRecordModel.cs
public class ImageUploadRecordModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string StudentId { get; set; } = string.Empty;
    public int Status { get; set; }
    public List<string> ImagePaths { get; set; } = new();   // ← 第 imageIndex 项被替换
    public string? Comments { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; set; }          // ← 旋转成功后更新
    public int Version { get; set; }
    public List<int> ImageRotations { get; set; } = new();   // ← 可选，前端累计角度
}

// src/Domain/Models/ImageFingerprintModel.cs
public class ImageFingerprintModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Hash { get; set; } = string.Empty;        // ← 旋转后被替换为新 hash
    public string StudentId { get; set; } = string.Empty;
    public Guid UploadRecordId { get; set; }                 // ← 与 record.Id 对齐
    public int ImageIndex { get; set; }                      // ← 保持不变
    public string OssPath { get; set; } = string.Empty;     // ← 替换为 newPath
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
```

### 2.4 图像处理依赖

```csharp
// SixLabors.ImageSharp (NuGet)
// 用法：
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;

using var image = await Image.LoadAsync(stream);
image.Mutate(x => x.Rotate(rotateMode));   // rotateMode ∈ { Rotate90, Rotate180, Rotate270 }
await image.SaveAsJpegAsync(outputStream);
```

### 2.5 OSS 服务接口（外部包）

```csharp
// Ruoyu.Study.Common.Oss.IOssService
public interface IOssService
{
    Task<Stream> DownloadAsync(string objectPath);
    Task<string> UploadAsync(byte[] data, string fileName, string contentType,
                             OssBucket bucket, string? folder = null);
    Task<bool> DeleteAsync(string objectPath);
    // ...
}
```

---

## 3. 数据流描述

### 3.1 高层流程图

```
[Caller: RotateUploadImageAsync(id, studentId, imageIndex, rotation)]
     │
     ▼
 1. GetByIdAndStudentIdAsync(id, studentId)
     │  └─ 记录不存在 → return false
     ▼
 2. imageIndex 越界检查（< 0 || >= record.ImagePaths.Count）
     │  └─ 越界 → return false
     ▼
 3. rotation 规范化：rotation = rotation % 360；负数 +360
     │
     ├─ 不在 {0,90,180,270} → return false
     └─ == 0 → return true（无副作用）
     ▼
 4. oldPath = record.ImagePaths[imageIndex]
     ▼
 5. try {
       ├─ a) DownloadAsync(oldPath) → stream
       ├─ b) Image.LoadAsync(stream) → image
       ├─ c) image.Mutate(x => x.Rotate(rotateMode))
       ├─ d) image.SaveAsJpegAsync(outputStream) → imageBytes
       ├─ e) UploadAsync(imageBytes, "upload_{imageIndex}.jpg", "image/jpeg",
       │                 OssBucket.Uploads, BuildOssFolder(studentId, id))
       │                 → newPath
       ├─ f) if (newPath != oldPath) { try { DeleteAsync(oldPath) } catch {/* 静默，不记录日志 */} }
       ├─ g) record.ImagePaths[imageIndex] = newPath
       ├─ h) record.UpdatedAt = DateTimeOffset.UtcNow
       ├─ i) RemoveByOssPathAsync(oldPath)          // 仅当 oldPath 非空
       ├─ j) ComputeSha256Hash(imageBytes) → newHash
       ├─ k) AddRangeAsync([ new ImageFingerprintModel { ..., Hash = newHash, OssPath = newPath, ... } ])
       ├─ l) UpdateAsync(record)
       └─ m) SaveChangesAsync()                      // 步骤 i/k/l 在此原子提交
    }
    catch (Exception ex) {
        LogError("Failed to rotate image: RecordId={RecordId}, ImageIndex={ImageIndex}", id, imageIndex)
        return false
    }
     ▼
 return true
```

### 3.2 事务边界说明

- **步骤 i/k/l 都在 SaveChangesAsync 之前执行**，它们通过 EF Core ChangeTracker 累积：
  - `RemoveByOssPathAsync(oldPath)` → 在 DbSet 上 Remove 匹配实体
  - `AddRangeAsync([newFingerprint])` → 在 DbSet 上 Add 新实体
  - `UpdateAsync(record)` → 在 DbSet 上 Update 记录实体
- **步骤 m (`SaveChangesAsync`)** 以单个数据库事务提交以上三类变更。
- **OSS 操作（a/e/f）在事务外**，失败时进入 catch → return false；由于步骤 i/k/l 未被提交，数据库不受影响。
- **步骤 f 的旧文件删除也在事务外**，并且有独立 try/catch，即使失败也不改变返回 true 的结果。

### 3.3 状态变更一览

| 步骤 | 变更内容 | 持久化时机 |
|------|----------|------------|
| g | `record.ImagePaths[imageIndex]` 内存中替换 | 步骤 l → 步骤 m |
| h | `record.UpdatedAt` 设置为 `UtcNow` | 步骤 l → 步骤 m |
| i | `image_fingerprint` 表中 `oss_path == oldPath` 的行被标记删除 | 步骤 m |
| k | `image_fingerprint` 表新增一行（新 hash、新路径） | 步骤 m |
| e | OSS 中出现新文件 `newPath` | 立即 |
| f | OSS 中旧文件 `oldPath` 被尝试删除（条件：`newPath != oldPath`） | 立即 |

---

## 4. 错误处理策略

| 错误场景 | 处理方式 | 返回值 | 日志级别 |
|----------|----------|--------|----------|
| 记录不存在（步骤 1） | 直接 return | `false` | 无 |
| `imageIndex` 越界（步骤 2） | 直接 return | `false` | 无 |
| `rotation` 非法（步骤 3） | 直接 return | `false` | 无 |
| `rotation == 0`（步骤 3） | 视为"无操作成功" | `true` | 无 |
| `DownloadAsync` / `Image.LoadAsync` / `SaveAsJpegAsync` / `UploadAsync` 抛异常 | 最外层 catch | `false` | Error（附带 RecordId / ImageIndex） |
| `DeleteAsync(oldPath)` 失败（步骤 f） | 内联 catch，静默（不记录日志） | `true`（整体） | 无（建议补充 Warning） |
| `RemoveByOssPathAsync` / `AddRangeAsync` / `UpdateAsync` / `SaveChangesAsync` 抛异常 | 最外层 catch | `false` | Error |

### 4.1 防御性原则

- **输入参数优先校验**：三个"直接 return false"分支都在任何 I/O 之前，避免无意义 OSS 访问。
- **不抛异常给上层**：业务预期内的所有失败都通过 `bool` 返回值表达；仅异常路径记录日志。
- **数据库一致性优先于 OSS 一致性**：数据库事务保证指纹 + 记录同步更新；OSS 旧文件清理为"尽力而为"，失败不回滚。

---

## 5. 依赖的外部模块接口

| 模块 | 用途 | 本模块调用的方法 |
|------|------|------------------|
| `Ruoyu.Study.Common.Oss.IOssService` | OSS 对象存储 | `DownloadAsync(string)` / `UploadAsync(byte[], string, string, OssBucket, string?)` / `DeleteAsync(string)` |
| `Ruoyu.Study.Student.Domain.Repositories.IImageUploadRecordRepository` | 上传记录读写 | `GetByIdAndStudentIdAsync(Guid, string)` / `UpdateAsync(ImageUploadRecordModel)` |
| `Ruoyu.Study.Student.Domain.Repositories.IImageFingerprintRepository` | 指纹表写入/删除 | `RemoveByOssPathAsync(string)` / `AddRangeAsync(List<ImageFingerprintModel>)` |
| `Ruoyu.Study.Student.Domain.IUnitOfWork` | 事务提交 | `SaveChangesAsync()` |
| `SixLabors.ImageSharp` | 图像处理 | `Image.LoadAsync(Stream)` / `Image<TPixel>.Mutate(...)` / `Image.SaveAsJpegAsync(Stream)` |
| `System.Security.Cryptography.SHA256` | hash 计算（通过 `ComputeSha256Hash`） | `SHA256.HashData(byte[])` |
| `Microsoft.Extensions.Logging.ILogger<ImageUploadDomainService>` | 日志 | `LogError(Exception, string, params object[])` / `LogWarning(Exception, string, params object[])` |

---

## 6. 可测试性设计

### 6.1 外部依赖全部接口注入

`ImageUploadDomainService` 的构造函数接受：
- `IImageUploadRecordRepository`
- `IImageFingerprintRepository`
- `IUnitOfWork`
- `IOssService`
- `IUploadAnalysisQueue` / `IUploadDispatcher`（与本模块无关，但仍注入）
- `IOptions<VlAnalyzerOptions>`
- `ILogger<ImageUploadDomainService>`

所有依赖都可用 Moq 或自定义 Stub 完全替换；单元测试不需要真实数据库或 OSS 账号。

### 6.2 纯函数与无状态私有方法

- `ComputeSha256Hash(byte[])`：`private static`，无依赖。在单元测试中，通过公开入口间接验证：旋转后新指纹 hash 与旋转前不同（因内容变更）。
- `BuildOssFolder(string, Guid)`：`private static`。通过断言 `UploadAsync` 被调用时 `folder` 参数形式正确（或更简单地：断言 `UploadAsync` 确实被调用即可）。

### 6.3 ImageSharp 的"可间接验证"设计

`Image.LoadAsync` / `Mutate` / `SaveAsJpegAsync` 不是接口，无法被 mock。策略：
- **单元测试**：传入**真实、最小的合法 JPEG 字节**（例如 1×1 像素 JPEG，~130 字节），让 ImageSharp 真实执行；断言最终 `imageBytes` 非空即可；不对输出像素级比对。
- **集成测试**：同上，使用稍大图片（例如 4×4），验证旋转后 `imageBytes` 的 hash 与旋转前不同。

### 6.4 可观测性点

- `LogError` 与 `LogWarning` 的可验证性：通过 `Mock<ILogger<ImageUploadDomainService>>` + `logger.Verify(l => l.Log(...))` 或自定义 `LoggerStub` 在断言层面检查错误路径是否记录。

### 6.5 禁止的反模式

- 禁止在 `RotateUploadImageAsync` 内部直接 `new StudentDbContext()` 或直接访问 `DbSet<>`。
- 禁止在该方法中调用 `SaveChangesAsync` 多次（目前仅调用一次；需防止未来有人在中间加一次）。
- 禁止把 `rotation` 直接作为 `RotateMode` 枚举值（`RotateMode` 是 `enum`，但 `RotateMode.Rotate90` 不等于整数 90，必须显式映射）。
