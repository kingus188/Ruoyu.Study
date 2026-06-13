# ImageUploadSubmit — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
src/services/ruoyu.student/
├── src/
│   ├── Domain/
│   │   ├── Models/
│   │   │   └── ImageUploadRecordModel.cs          # 上传记录领域模型
│   │   ├── Services/
│   │   │   └── ImageUploadDomainService.cs         # 领域服务 (核心逻辑)
│   │   └── Repositories/
│   │       └── IImageUploadRecordRepository.cs     # 仓储接口
│   └── Database/
│       └── Repositories/
│           └── ImageUploadRecordRepository.cs      # 仓储实现 (EF Core + PostgreSQL)
├── test/
│   └── Services/
│       └── ImageUploadDomainServiceTests.cs        # 单元测试
└── docs/modules/ImageUpload/ImageUploadSubmit/              # 本文档所在目录
    ├── 01-FEATURE.md
    ├── 02-SPEC.md
    ├── 03-DESIGN.md
    ├── 04-TASKS.md
    ├── 05-TESTS.md
    └── 06-CONVENTIONS.md
```

本功能依赖 `image_upload_record` 表，完整字段定义、索引和约束见 [database/tables/image_upload_record.md](../../../database/tables/image_upload_record.md)。

关键依赖项：

- 表：`image_upload_record`
- 核心字段：`student_id`、`status`、`image_paths`、`image_rotations`、`version`
- 关键索引：`(student_id, status)` 用于按学生和状态筛选、`(status, updated_at)` 用于清理 Worker
- 并发控制：`version` 使用 IsConcurrencyToken
- 事务边界：上传记录状态变更与指纹写入在同一 `SaveChangesAsync` 中提交

## 关键接口签名和数据结构定义

### 枚举与返回值

```csharp
// src/Domain/Services/ImageUploadDomainService.cs
public enum UploadStatus
{
    Pending = 1,
    Processing = 2,
    UnderReview = 3,
    Failed = 4,
    Returned = 5
}

public class UploadImagesResult
{
    public bool Success { get; set; }
    public ImageUploadRecordModel? Record { get; set; }
    public List<DuplicateImageInfo> Duplicates { get; set; } = new();
}

public class ImageUploadRecordModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string StudentId { get; set; } = string.Empty;
    public int Status { get; set; }
    public List<string> ImagePaths { get; set; } = new();
    public string? Comments { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; set; }
    public int Version { get; set; }
    public List<int> ImageRotations { get; set; } = new();
}
```

### 本功能涉及的领域服务方法签名

```csharp
// 从字节数组创建上传记录（含去重、OSS上传、指纹入库、事务保存、入分析队列）
public async Task<UploadImagesResult> UploadImagesAsync(
    ImageUploadRecordModel record, List<byte[]> images);

// 从 staging OSS 路径创建上传记录（从 staging 下载计算 hash、复制到正式目录）
public async Task<UploadImagesResult> UploadImagesFromStagingAsync(
    ImageUploadRecordModel record, List<string> stagingPaths);

// 按 id + studentId 查询单条记录
public async Task<ImageUploadRecordModel?> GetUploadRecordAsync(
    Guid id, string studentId);

// 分页查询学生的上传记录
public async Task<(List<ImageUploadRecordModel> Items, int TotalCount)> GetUploadRecordsAsync(
    string studentId, int status, int page, int pageSize);

// 删除记录（可选择是否清理 OSS）
public async Task<bool> DeleteUploadRecordAsync(
    Guid id, string studentId, bool deleteOssFiles = true);

// 按 hash 批量校验图片是否已存在
public async Task<List<ImageExistenceResult>> CheckImagesExistAsync(
    string studentId, List<string> imageHashes);
```

### 仓储接口

```csharp
// src/Domain/Repositories/IImageUploadRecordRepository.cs
public interface IImageUploadRecordRepository
{
    Task AddAsync(ImageUploadRecordModel model);
    Task<ImageUploadRecordModel?> GetByIdAsync(Guid id);
    Task<ImageUploadRecordModel?> GetByIdAndStudentIdAsync(Guid id, string studentId);
    Task<(List<ImageUploadRecordModel> Items, int TotalCount)> GetListAsync(
        string studentId, int status, int page, int pageSize);
    Task<bool> DeleteAsync(Guid id);
    Task UpdateAsync(ImageUploadRecordModel model);
    Task<List<ImageUploadRecordModel>> GetExpiredRecordsAsync(int status, DateTimeOffset cutoff, int limit);
    Task<List<ImageUploadRecordModel>> GetByStatusAsync(int status, int limit);
}
```

### 注入的外部依赖

```csharp
// 构造函数签名
public ImageUploadDomainService(
    IImageUploadRecordRepository uploadRecordRepository,
    IImageFingerprintRepository imageFingerprintRepository,
    IUnitOfWork unitOfWork,
    IOssService ossService,
    IUploadAnalysisQueue analysisQueue,
    IUploadDispatcher uploadDispatcher,
    IOptions<VlAnalyzerOptions> vlOptions,
    ILogger<ImageUploadDomainService> logger)
```

- `IImageUploadRecordRepository`：本功能主表仓储
- `IImageFingerprintRepository`：图片指纹/去重仓储，提供 `GetByHashesAndStudentIdAsync`、`AddRangeAsync`
- `IUnitOfWork`：事务控制，提供 `SaveChangesAsync`
- `IOssService`：OSS 上传/下载/复制/删除
- `IUploadAnalysisQueue`：分析入队，提供 `Enqueue(Guid recordId)`
- `IUploadDispatcher`：分析任务调度（当前上传流程中未使用，保留供后续分派场景扩展）
- `IOptions<VlAnalyzerOptions>`：是否启用自动分析的开关
- `ILogger<ImageUploadDomainService>`：日志记录

## 数据流描述（步骤序列）

### 典型上传流程 (`UploadImagesAsync`)

1. 客户端传入 `record` 骨架（含 `StudentId`、可选 `Comments`）与图片字节列表。
2. 对每张图片计算 `SHA256` 哈希 → `hashes`。
3. 同批次去重：若 `hashes` 内存在重复，立即返回 `Success=false`，数据库和 OSS 均不写入。
4. 跨批次去重：调用 `_imageFingerprintRepository.GetByHashesAndStudentIdAsync` 查询该学生历史指纹；若命中则返回重复信息。
5. 进入事务保护的写入阶段：
   - 为记录分配新 `Guid`、状态设为 `Pending`、`CreatedAt = DateTimeOffset.UtcNow`。
   - 调用 `_ossService.UploadAsync` 把每张图片上传到 `uploads/{studentId}/{YYYY}/{MM}/{DD}/{recordId}/upload_{i}.jpg`，得到 OSS 路径列表。
   - 对每张图片创建指纹：`{Id, Hash, StudentId, UploadRecordId, ImageIndex, OssPath, CreatedAt}`。
   - 调用 `_imageFingerprintRepository.AddRangeAsync` 写入指纹，调用 `_uploadRecordRepository.AddAsync` 写入记录。
   - 调用 `_unitOfWork.SaveChangesAsync` 提交事务。
6. 若 `VlAnalyzerOptions.IsConfigured == true`，调用 `_analysisQueue.Enqueue(record.Id)`；否则直接把状态设为 `UnderReview`。
7. 返回 `Success=true` 与完整 `Record`。
8. **失败回滚**：若步骤 5 中的 OSS 或数据库操作抛异常，则对已上传的 OSS 文件逐个调用 `SafeDeleteOssFileAsync`，然后把原异常向上抛出。

### Staging 上传流程 (`UploadImagesFromStagingAsync`)

1. 客户端传入 `record` 骨架与 staging OSS 路径列表。
2. 对每个 staging 路径：调用 `_ossService.DownloadAsync` 下载内容，计算 SHA-256 哈希。
3. 同批次与跨批次去重检查（同 `UploadImagesAsync` 步骤 3-4）。
4. 进入事务保护的写入阶段：
   - 为记录分配新 `Guid`、状态设为 `Pending`。
   - 调用 `_ossService.CopyObjectAsync` 把 staging 文件复制到正式目录。
   - 调用 `_ossService.DeleteAsync` 删除 staging 文件。
   - 写入指纹与记录，提交事务。
5. 入分析队列（同 `UploadImagesAsync` 步骤 6）。

## 错误处理策略

- **参数校验**：在领域服务层前置判空与状态检查，避免无效数据进入仓储。
- **状态保护**：删除操作在 `Processing` 状态下被拒绝。
- **事务保护**：凡是涉及"记录 + 指纹"双写的路径均由 `IUnitOfWork.SaveChangesAsync` 一次性提交，避免数据库层面的部分写入。
- **OSS 回滚**：写入阶段若抛异常，对已成功上传的 OSS 文件调用 `SafeDeleteOssFileAsync`；该方法内部也使用 try/catch，避免 OSS 侧失败再次导致上层崩溃。
- **日志**：关键失败路径使用 `_logger.LogError` 记录异常与上下文（如学生 ID、记录 ID）。

## 依赖的外部模块接口

| 接口 | 提供能力 | 所在模块 |
| --- | --- | --- |
| `IImageUploadRecordRepository` | 记录 CRUD、分页、过期查询、状态查询 | `Ruoyu.Study.Student.Domain.Repositories` |
| `IImageFingerprintRepository` | 指纹 CRUD、按 hash+studentId 去重查询 | `Ruoyu.Study.Student.Domain.Repositories` |
| `IUnitOfWork` | 事务提交 `SaveChangesAsync` | `Ruoyu.Study.Student.Domain` |
| `IOssService` | `UploadAsync/DownloadAsync/DeleteAsync/CopyObjectAsync` | `Ruoyu.Study.Common.Oss` |
| `IUploadAnalysisQueue` | `Enqueue(Guid recordId)` | 外部分析模块 |
| `IUploadDispatcher` | 分析分派（当前上传流程中未使用） | 外部分析模块 |
| `IOptions<VlAnalyzerOptions>` | 分析开关配置 | `Microsoft.Extensions.Options` |
| `ILogger<ImageUploadDomainService>` | 日志 | `Microsoft.Extensions.Logging` |

## 可测试性设计

- **依赖注入接口化**：`IImageUploadRecordRepository`、`IImageFingerprintRepository`、`IOssService`、`IUploadAnalysisQueue`、`IUploadDispatcher`、`IUnitOfWork` 全部通过构造函数注入，可被 Moq 替换。
- **时间可替换**：当前代码直接使用 `DateTimeOffset.UtcNow`；测试基类 `TestBase` 通过真实数据库上下文验证，测试不依赖精确时间戳，只做范围断言。
- **纯函数计算**：`ComputeSha256Hash` 为静态纯函数，易于独立验证。
- **配置开关**：`VlAnalyzerOptions.IsConfigured` 控制分析队列是否入队，测试时可关闭从而避免对外部队列的依赖。
- **失败路径可触发**：Moq 回调与 `ThrowsAsync` 可精确模拟 OSS/Database 失败，验证回滚逻辑。
