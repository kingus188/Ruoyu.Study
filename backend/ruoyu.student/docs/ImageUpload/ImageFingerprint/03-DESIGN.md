# ImageFingerprint — 架构与设计 (DESIGN)

## 1. 目录与文件结构

```
backend/ruoyu.student/
├── docs/ImageUpload/ImageFingerprint/
│   ├── FEATURE.md              ← 本功能的文档入口（本文档索引由 FEATURE.md 提供）
│   ├── SPEC.md
│   ├── DESIGN.md               ← 本文件
│   ├── TASKS.md
│   ├── TESTS.md
│   └── CONVENTIONS.md
│
├── src/
│   ├── Domain/
│   │   ├── Models/
│   │   │   └── ImageFingerprintModel.cs         ← 领域模型 + DuplicateImageInfo + ImageExistenceResult
│   │   ├── Repositories/
│   │   │   └── IImageFingerprintRepository.cs   ← 仓储接口
│   │   └── Services/
│   │       └── ImageUploadDomainService.cs      ← 包含 ComputeSha256Hash 与所有去重/指纹维护逻辑
│   │
│   └── Database/
│       ├── Entities/
│       │   └── ImageFingerprintEntity.cs        ← EF Core 实体（映射 image_fingerprint 表）
│       ├── Repositories/
│       │   └── ImageFingerprintRepository.cs    ← 仓储实现（EF Core）
│       ├── StudentDbContext.cs                  ← DbContext + 索引/外键配置
│       └── Migrations/
│           └── 20260503023934_AddImageUploadTables.cs  ← image_fingerprint 表创建迁移
│
└── tests/
    └── (由各测试项目自行放置 ImageFingerprintTests.cs 等)
```

### 1.1 文件职责精确到每个文件

| 文件 | 职责 | 不得变更的公共 API |
|------|------|--------------------|
| `ImageFingerprintModel.cs` | 定义 `ImageFingerprintModel`、`DuplicateImageInfo`、`ImageExistenceResult` 三个 POCO | 字段名与类型不可变 |
| `IImageFingerprintRepository.cs` | 定义仓储契约 | 6 个方法签名不可变 |
| `ImageFingerprintRepository.cs` | 将领域模型与 EF Core 实体互相映射，实现仓储接口 | 内部实现可重构，对外契约不变 |
| `ImageFingerprintEntity.cs` | EF Core 实体类，表名为 `image_fingerprint` | 列名、约束、索引在 DbContext 中配置 |
| `StudentDbContext.cs` | 定义 `DbSet<ImageFingerprintEntity>`，配置 `(hash, student_id)` 索引与 `upload_record_id` 外键+级联删除 | 变更需走迁移 |
| `ImageUploadDomainService.cs` | 暴露 `UploadImagesAsync` / `UploadImagesFromStagingAsync` / `AppendImagesToRecordAsync` / `CheckImagesExistAsync` / `RemoveImagesFromRecordAsync` / `RemoveImageFromRecordAsync` / `RotateUploadImageAsync` / `DeleteUploadRecordAsync` 等入口，内部使用 `ComputeSha256Hash` + `IImageFingerprintRepository` 完成去重与指纹维护 | 公开方法签名改变需评审 |

---

## 2. 关键接口签名与数据结构

### 2.1 领域模型

```csharp
// src/Domain/Models/ImageFingerprintModel.cs
public class ImageFingerprintModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Hash { get; set; } = string.Empty;          // 64 位小写 hex
    public string StudentId { get; set; } = string.Empty;
    public Guid UploadRecordId { get; set; }
    public int ImageIndex { get; set; }
    public string OssPath { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class DuplicateImageInfo
{
    public int ImageIndex { get; set; }
    public Guid UploadRecordId { get; set; }                  // 历史记录 Id；同批内重复时为 Guid.Empty
    public DateTimeOffset CreatedAt { get; set; }
}

public class ImageExistenceResult
{
    public int ImageIndex { get; set; }
    public bool Exists { get; set; }
    public Guid UploadRecordId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
```

### 2.2 仓储接口

```csharp
// src/Domain/Repositories/IImageFingerprintRepository.cs
public interface IImageFingerprintRepository
{
    Task AddRangeAsync(List<ImageFingerprintModel> models);
    Task<List<ImageFingerprintModel>> GetByHashesAndStudentIdAsync(List<string> hashes, string studentId);
    Task RemoveByUploadRecordIdAsync(Guid uploadRecordId);
    Task RemoveByOssPathAsync(string ossPath);
    Task<bool> ExistsByOssPathAsync(string ossPath);
    Task<List<string>> GetAllOssPathsAsync();
}
```

### 2.3 核心私有方法

```csharp
// src/Domain/Services/ImageUploadDomainService.cs
private static string ComputeSha256Hash(byte[] imageBytes)
{
    var hashBytes = SHA256.HashData(imageBytes);
    return Convert.ToHexString(hashBytes).ToLowerInvariant();
}
```

### 2.4 数据库实体与配置

```csharp
// src/Database/Entities/ImageFingerprintEntity.cs
[Table("image_fingerprint")]
public class ImageFingerprintEntity
{
    [Key]     [Column("id")]                     public Guid Id { get; set; } = Guid.NewGuid();
    [Required][Column("hash")]      [MaxLength(64)] public string Hash { get; set; } = string.Empty;
    [Required][Column("student_id")][MaxLength(36)] public string StudentId { get; set; } = string.Empty;
    [Required][Column("upload_record_id")]       public Guid UploadRecordId { get; set; }
              [Column("image_index")]            public int ImageIndex { get; set; }
    [Required][Column("oss_path")]               public string OssPath { get; set; } = string.Empty;
              [Column("created_at")]             public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    [ForeignKey("UploadRecordId")] public virtual ImageUploadRecordEntity UploadRecord { get; set; } = null!;
}

// src/Database/StudentDbContext.cs — OnModelCreating
modelBuilder.Entity<ImageFingerprintEntity>(entity =>
{
    entity.HasIndex(e => new { e.Hash, e.StudentId });     // IX_image_fingerprint_hash_student_id
    entity.HasIndex(e => e.UploadRecordId);                // IX_image_fingerprint_upload_record_id
    entity.HasOne(e => e.UploadRecord)
          .WithMany()
          .HasForeignKey(e => e.UploadRecordId)
          .OnDelete(DeleteBehavior.Cascade);
});
```

### 2.5 依赖注入链

| 类型 | 来源 |
|------|------|
| `ImageUploadDomainService` | 构造函数注入以下 5 项 + 配置 + Logger |
| `IImageUploadRecordRepository` | 由 DI 提供（Scoped） |
| `IImageFingerprintRepository` | 由 DI 提供 → 实现为 `ImageFingerprintRepository` (Scoped) |
| `IUnitOfWork` | 由 DI 提供 → `StudentDbContext` 本身即为 SaveChanges 的执行者 |
| `IOssService` | `Ruoyu.Study.Common.Oss` 包 |
| `IUploadAnalysisQueue` / `IUploadDispatcher` | 由 DI 提供（与指纹逻辑无直接耦合） |
| `ILogger<ImageUploadDomainService>` | Microsoft.Extensions.Logging |

---

## 3. 数据流描述

### 3.1 上传路径（以 `UploadImagesAsync` 为例）

```
[Caller]
    │
    ▼
ImageUploadDomainService.UploadImagesAsync(record, images)
    │
    ├─ 1. 对每张图片计算 hash = ComputeSha256Hash(imageBytes)
    │
    ├─ 2. 在本批内部查重（Dictionary<string, int> seenHashes）
    │     └─ 若命中 → return Success=false, Duplicates=[{ImageIndex}]
    │
    ├─ 3. 调用 IImageFingerprintRepository.GetByHashesAndStudentIdAsync(hashes, record.StudentId)
    │     └─ 若返回 Count > 0 → return Success=false, Duplicates=[...]
    │
    ├─ 4. 对每张图片调用 IOssService.UploadAsync，得到 ossPath 列表
    │
    ├─ 5. 为每张图片构造 ImageFingerprintModel
    │     ├─ Id = Guid.NewGuid()
    │     ├─ Hash = 第 1 步得到的 hash
    │     ├─ StudentId = record.StudentId
    │     ├─ UploadRecordId = record.Id
    │     ├─ ImageIndex = i
    │     ├─ OssPath = 第 4 步得到的路径
    │     └─ CreatedAt = DateTimeOffset.UtcNow
    │
    ├─ 6. 调用 IImageFingerprintRepository.AddRangeAsync(fingerprints)
    │
    ├─ 7. 调用 IImageUploadRecordRepository.AddAsync(record)
    │
    ├─ 8. 调用 IUnitOfWork.SaveChangesAsync  —— 上述 6/7 在同一事务提交
    │
    └─ 9. 若途中抛异常 → SafeDeleteOssFilesAsync 回滚 OSS 文件
```

### 3.2 删除路径（以 `DeleteUploadRecordAsync` 为例）

```
[Caller]
    │
    ▼
DeleteUploadRecordAsync(id, studentId, deleteOssFiles=true)
    │
    ├─ 1. 校验记录存在、且状态非 Processing
    │
    ├─ 2. IImageFingerprintRepository.RemoveByUploadRecordIdAsync(id)
    │
    ├─ 3. IImageUploadRecordRepository.DeleteAsync(id)
    │
    ├─ 4. IUnitOfWork.SaveChangesAsync
    │
    └─ 5. 若 deleteOssFiles=true → SafeDeleteOssFilesAsync(record.ImagePaths)
```

### 3.3 旋转图片路径

```
RotateUploadImageAsync(id, studentId, imageIndex, rotation)
    │
    ├─ 1. 下载 OSS 原图 → ImageSharp 旋转 → 保存回 byte[]
    │
    ├─ 2. 重新上传到 OSS（可能覆盖原路径）
    │
    ├─ 3. ComputeSha256Hash(newBytes) 得到新 hash
    │
    ├─ 4. RemoveByOssPathAsync(oldPath)
    │    └─ 同时 AddRangeAsync([ newFingerprint ])
    │
    ├─ 5. 更新 record.ImagePaths[imageIndex] = newPath
    │    └─ 更新 record.UpdatedAt
    │
    └─ 6. IUnitOfWork.SaveChangesAsync
```

### 3.4 存在性预检

```
CheckImagesExistAsync(studentId, hashes)
    │
    ├─ 1. GetByHashesAndStudentIdAsync(hashes, studentId)
    │
    ├─ 2. 构造 Dictionary(hash → fingerprint)
    │
    └─ 3. 对每个输入 hash 按原索引构造 ImageExistenceResult 返回
```

---

## 4. 错误处理策略

| 错误场景 | 处理方式 | 返回值 / 异常 |
|----------|----------|----------------|
| `ComputeSha256Hash(null)` | 不主动捕获 | 抛 `ArgumentNullException`（由调用方上层 `try/catch`） |
| 同批上传内重复 | 立即返回 | `UploadImagesResult { Success=false, Duplicates=[{ImageIndex, UploadRecordId=Guid.Empty}] }` |
| 历史记录冲突 | 立即返回 | `UploadImagesResult { Success=false, Duplicates=[{ImageIndex, UploadRecordId, CreatedAt}] }` |
| OSS 上传失败 | `try/catch` + 回滚已上传文件 → 重新抛出 | 原始 `IOException` 或 `HttpRequestException` 冒泡给调用方 |
| DbUpdateException（数据库唯一冲突兜底） | 冒泡给调用方；由上层转 500 / 业务异常 | `DbUpdateException` |
| `RemoveImageFromRecordAsync` 越界索引 | 返回 `{ Success=false, Message="图片索引无效" }` | 不抛异常 |
| `RotateUploadImageAsync` 非法角度 | 返回 `false`，不修改数据库 | 不抛异常 |
| OSS 删除失败 | `SafeDeleteOssFile(s)Async` 捕获并记录 `Warning` 日志 | 不影响数据库事务结果 |
| `CheckImagesExistAsync` 空集合输入 | 返回空列表 | 不抛异常 |

**原则**：业务预期内的失败（如重复、越界）通过返回对象承载；不可预期的 I/O / 数据库异常向上抛出，由最外层中间件统一日志与响应。

---

## 5. 依赖的外部模块接口

| 接口 | 提供方 | 本模块用到的方法 |
|------|--------|------------------|
| `Ruoyu.Study.Common.Oss.IOssService` | `Ruoyu.Study.Common.Oss` 包 | `UploadAsync`, `DownloadAsync`, `CopyObjectAsync`, `DeleteAsync` |
| `Ruoyu.Study.Student.Domain.Repositories.IImageUploadRecordRepository` | 本仓库 Domain | `AddAsync`, `GetByIdAndStudentIdAsync`, `UpdateAsync`, `DeleteAsync`, `GetListAsync` |
| `Ruoyu.Study.Student.Domain.IUnitOfWork` | 本仓库 Domain | `SaveChangesAsync` |
| `System.Security.Cryptography.SHA256` | BCL | `HashData(byte[])` |
| `SixLabors.ImageSharp` (仅 Rotate 路径) | NuGet | `Image.LoadAsync`, `Mutate + Rotate`, `SaveAsJpegAsync` |
| `Microsoft.Extensions.Logging.ILogger<>` | ASP.NET Core | `LogInformation`, `LogWarning`, `LogError` |

---

## 6. 可测试性设计

### 6.1 外部依赖必须通过接口注入

- `IImageFingerprintRepository`、`IImageUploadRecordRepository`、`IUnitOfWork`、`IOssService`、`IUploadAnalysisQueue`、`IUploadDispatcher` 全部为接口，可被 Moq 完全替代。
- `ImageUploadDomainService` 的构造函数公开，测试中可以直接 `new ImageUploadDomainService(mockRecordRepo.Object, mockFingerprintRepo.Object, ...)`。

### 6.2 时间与随机数

- `DateTimeOffset.UtcNow` 直接使用于"创建时间"字段；测试中通过"时间必须位于调用前后 5 秒内"的宽松断言验证，不引入额外 `TimeProvider` 抽象（当前约定，如日后需要可单独评估）。
- `Guid.NewGuid()` 用于主键与失败时上传记录 id；测试中通过 mock 间接验证（如 `AddRangeAsync` 被调用时传入的条数）。

### 6.3 复杂算法拆分为纯函数

- `ComputeSha256Hash` 为 `private static string ComputeSha256Hash(byte[])`，无外部依赖、无副作用；测试中通过公开入口路径覆盖。
- 去重逻辑（同批 `seenHashes` + 跨批 `GetByHashesAndStudentIdAsync`）拆分为独立步骤，每步的输入输出可单独断言。

### 6.4 测试友好的公开 API 形状

- 所有去重路径返回 `UploadImagesResult`，字段 `Success / Record / Duplicates` 均为公开可读属性，便于断言。
- `CheckImagesExistAsync` 返回 `List<ImageExistenceResult>`，索引与输入顺序一致，便于逐项断言。
- `RemoveImagesFromRecordResult` 暴露 `RemainingImageCount`，便于验证"删除后剩余图片数"。

### 6.5 禁止的反模式

- 禁止在 `ImageFingerprintRepository` 中直接 `new StudentDbContext()`；必须通过构造注入。
- 禁止在领域层直接访问 `DbSet<ImageFingerprintEntity>`。
- 禁止在与指纹相关的公开方法上使用 `static`（会破坏依赖注入与可测性）。
