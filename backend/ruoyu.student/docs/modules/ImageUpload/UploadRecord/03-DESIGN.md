# UploadRecord — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
backend/ruoyu.student/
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
└── docs/modules/ImageUpload/UploadRecord/                  # 本文档所在目录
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
    Completed = 3,
    Failed = 4,
    Returned = 5
}

public class UploadImagesResult
{
    public bool Success { get; set; }
    public ImageUploadRecordModel? Record { get; set; }
    public List<DuplicateImageInfo> Duplicates { get; set; } = new();
}

public class RemoveImageFromRecordResult
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public bool RecordDeleted { get; set; }
    public int RemainingImageCount { get; set; }
}

public class RemoveImagesFromRecordResult
{
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public bool RecordDeleted { get; set; }
    public int RemainingImageCount { get; set; }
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

### 领域服务方法签名

```csharp
// 从字节数组创建上传记录（含去重、OSS上传、指纹入库、事务保存、入分析队列）
public async Task<UploadImagesResult> UploadImagesAsync(
    ImageUploadRecordModel record, List<byte[]> images);

// 从 staging OSS 路径创建上传记录（从 staging 下载计算 hash、复制到正式目录）
public async Task<UploadImagesResult> UploadImagesFromStagingAsync(
    ImageUploadRecordModel record, List<string> stagingPaths);

// 向已有记录追加图片（从 staging 路径）
public async Task<UploadImagesResult> AppendImagesToRecordAsync(
    Guid recordId, string studentId, List<string> stagingPaths);

// 按 id + studentId 查询单条记录
public async Task<ImageUploadRecordModel?> GetUploadRecordAsync(
    Guid id, string studentId);

// 分页查询学生的上传记录
public async Task<(List<ImageUploadRecordModel> Items, int TotalCount)> GetUploadRecordsAsync(
    string studentId, int status, int page, int pageSize);

// 删除记录（可选择是否清理 OSS）
public async Task<bool> DeleteUploadRecordAsync(
    Guid id, string studentId, bool deleteOssFiles = true);

// 审核后清理：空记录才删除
public async Task<bool> DeleteUploadRecordAfterReviewAsync(
    Guid id, string studentId);

// 标记完成
public async Task<bool> MarkUploadRecordCompletedAsync(Guid id, string studentId);

// 重置状态；目标为 Pending 时重入分析队列
public async Task<bool> ResetUploadRecordStatusAsync(
    Guid id, string studentId, UploadStatus targetStatus);

// 按索引移除单张图片
public async Task<RemoveImageFromRecordResult> RemoveImageFromRecordAsync(
    Guid id, string studentId, int imageIndex);

// 按 OSS 路径列表批量移除图片
public async Task<RemoveImagesFromRecordResult> RemoveImagesFromRecordAsync(
    Guid id, string studentId, List<string> imagePathsToRemove);

// 标记为退回并设置备注
public async Task<bool> MarkUploadRecordAsReturnedAsync(
    Guid id, string studentId, string comments);

// 创建状态为 Returned 的记录（管理员补救/迁移场景）
public async Task<UploadImagesResult> CreateReturnedRecordAsync(
    string studentId, List<string> imagePaths, string comments);

// 按 hash 批量校验图片是否已存在
public async Task<List<ImageExistenceResult>> CheckImagesExistAsync(
    string studentId, List<string> imageHashes);

// 旋转指定索引的图片：0/90/180/270 度
public async Task<bool> RotateUploadImageAsync(
    Guid id, string studentId, int imageIndex, int rotation);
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
- `IImageFingerprintRepository`：图片指纹/去重仓储，提供 `GetByHashesAndStudentIdAsync`、`AddRangeAsync`、`RemoveByUploadRecordIdAsync`、`RemoveByOssPathAsync`
- `IUnitOfWork`：事务控制，提供 `SaveChangesAsync`
- `IOssService`：OSS 上传/下载/复制/删除
- `IUploadAnalysisQueue`：分析入队，提供 `Enqueue(Guid recordId)`
- `IUploadDispatcher`：分析任务调度（当前实现中用于错误路径分派）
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
6. 若 `VlAnalyzerOptions.IsConfigured == true`，调用 `_analysisQueue.Enqueue(record.Id)`；否则直接把状态设为 `Completed`。
7. 返回 `Success=true` 与完整 `Record`。
8. **失败回滚**：若步骤 5 中的 OSS 或数据库操作抛异常，则对已上传的 OSS 文件逐个调用 `SafeDeleteOssFileAsync`，然后把原异常向上抛出。

### 图片移除流程 (`RemoveImageFromRecordAsync`)

1. 调用 `GetByIdAndStudentIdAsync` 读取记录；不存在 → `{Success=false, Message="记录不存在"}`。
2. 若 `Status == Processing` → `{Success=false, Message="记录正在处理中"}`。
3. 若 `imageIndex` 超出范围 → `{Success=false, Message="图片索引无效"}`。
4. 若只剩这一张图片：
   - 调用 `RemoveByUploadRecordIdAsync` 删除指纹、`DeleteAsync` 删除记录、`SaveChangesAsync` 提交、`SafeDeleteOssFileAsync` 删除对应 OSS 文件。
   - 返回 `{Success=true, RecordDeleted=true, RemainingImageCount=0}`。
5. 否则：
   - 从 `ImagePaths` 中按索引删除对应路径，更新 `UpdatedAt = UtcNow`。
   - 按旧 OSS 路径删除指纹，`UpdateAsync` 更新记录，提交事务。
   - `SafeDeleteOssFileAsync` 删除对应 OSS 文件。
   - 返回 `{Success=true, RecordDeleted=false, RemainingImageCount=ImagePaths.Count}`。

### 状态流转

```
Pending ──分析队列消费──▶ Processing ──成功──▶ Completed
   │                       │                       │
   │                       │ 失败                  │
   │                       ▼                       │
   │                    Failed                     │
   │                                                 │
   └──学生/教师操作──▶ Returned ◀──教师退回操作──┘
              │
              └──追加图片后──▶ Pending（并重入队列）
```

## 错误处理策略

- **参数校验**：在领域服务层前置判空与状态检查，避免无效数据进入仓储。
- **状态保护**：所有写操作在 `Processing` 状态下被拒绝（只读操作 `Get*Async` 无此限制）。
- **事务保护**：凡是涉及"记录 + 指纹"双写的路径均由 `IUnitOfWork.SaveChangesAsync` 一次性提交，避免数据库层面的部分写入。
- **OSS 回滚**：写入阶段若抛异常，对已成功上传的 OSS 文件调用 `SafeDeleteOssFileAsync`；该方法内部也使用 try/catch，避免 OSS 侧失败再次导致上层崩溃。
- **日志**：关键失败路径使用 `_logger.LogError` 记录异常与上下文（如学生 ID、记录 ID）。
- **幂等**：`DeleteUploadRecordAfterReviewAsync` 在记录不存在时视为成功；`MarkUploadRecordCompletedAsync` 在已 Completed 时视为成功。

## 依赖的外部模块接口

| 接口 | 提供能力 | 所在模块 |
| --- | --- | --- |
| `IImageUploadRecordRepository` | 记录 CRUD、分页、过期查询、状态查询 | `Ruoyu.Study.Student.Domain.Repositories` |
| `IImageFingerprintRepository` | 指纹 CRUD、按 hash+studentId 去重查询 | `Ruoyu.Study.Student.Domain.Repositories` |
| `IUnitOfWork` | 事务提交 `SaveChangesAsync` | `Ruoyu.Study.Student.Domain` |
| `IOssService` | `UploadAsync/DownloadAsync/DeleteAsync/CopyObjectAsync` | `Ruoyu.Study.Common.Oss` |
| `IUploadAnalysisQueue` | `Enqueue(Guid recordId)` | 外部分析模块 |
| `IUploadDispatcher` | 分析分派 | 外部分析模块 |
| `IOptions<VlAnalyzerOptions>` | 分析开关配置 | `Microsoft.Extensions.Options` |
| `ILogger<ImageUploadDomainService>` | 日志 | `Microsoft.Extensions.Logging` |

## 可测试性设计

- **依赖注入接口化**：`IImageUploadRecordRepository`、`IImageFingerprintRepository`、`IOssService`、`IUploadAnalysisQueue`、`IUploadDispatcher`、`IUnitOfWork` 全部通过构造函数注入，可被 Moq 替换。
- **时间可替换**：当前代码直接使用 `DateTimeOffset.UtcNow`；测试基类 `TestBase` 通过真实数据库上下文验证，测试不依赖精确时间戳，只做范围断言。
- **纯函数计算**：`ComputeSha256Hash` 为静态纯函数，易于独立验证。
- **配置开关**：`VlAnalyzerOptions.IsConfigured` 控制分析队列是否入队，测试时可关闭从而避免对外部队列的依赖。
- **失败路径可触发**：Moq 回调与 `ThrowsAsync` 可精确模拟 OSS/Database 失败，验证回滚逻辑。
