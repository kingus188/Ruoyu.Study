# ImageRotation — 规范约定 (06-CONVENTIONS.md)

## 1. 命名约定

### 1.1 类型 / 方法

| 类别 | 规则 | 示例 |
|------|------|------|
| 公开入口方法 | PascalCase，带 `Async` 后缀 | `RotateUploadImageAsync` |
| 私有辅助方法 | PascalCase，带 `Async` 后缀 | `ComputeSha256Hash`（同步无后缀）、`BuildOssFolder`、`SafeDeleteOssFileAsync`、`SafeDeleteOssFilesAsync` |
| 返回值类型 | 业务"是否成功"使用 `Task<bool>`；无需对象承载；如后续需要更多信息，可封装为 `{bool Success, string? Message}` 对象，保留现有 bool 版本做重载 | `Task<bool> RotateUploadImageAsync(...)` |
| 测试类 | `被测类名 + 功能 + Tests` | `ImageUploadDomainServiceRotationTests` |
| 测试方法 | `方法名_场景_预期行为` | `RotateUploadImageAsync_RotationZero_ReturnsTrueNoOps`、`RotateUploadImageAsync_DownloadThrows_ReturnsFalseWithLog` |
| 逻辑分组 | 建议使用 `#region ImageRotation` / `#endregion` 做分组，便于在大文件中定位（可选） | 与 `ImageUploadDomainService` 中其他模块风格一致 |

### 1.2 字段 / 属性 / 参数

| 类别 | 规则 | 示例 |
|------|------|------|
| 公开属性 | PascalCase | `Id`, `StudentId`, `ImagePaths`, `UpdatedAt`, `Hash`, `OssPath` |
| 私有字段（依赖项） | camelCase 加下划线前缀 | `_uploadRecordRepository`, `_imageFingerprintRepository`, `_unitOfWork`, `_ossService`, `_logger` |
| 方法参数 | camelCase | `id`, `studentId`, `imageIndex`, `rotation`, `oldPath`, `newPath`, `imageBytes` |
| 常量 / magic number | 避免 magic number；角度的合法集合是 {0, 90, 180, 270} | `rotation is not (0 or 90 or 180 or 270)` |

### 1.3 OSS 路径

- 新上传文件名固定：`$"upload_{imageIndex}.jpg"`
- 新上传 folder 使用 `BuildOssFolder(studentId, id)`，与上传时命名一致（学生 ID / 年月日 / recordId）
- 完整路径示例：`uploads/{studentId}/{yyyy}/{MM}/{dd}/{recordId}/upload_{imageIndex}.jpg`

### 1.4 Hash

- 使用 `ComputeSha256Hash(imageBytes)`，输出 64 位小写十六进制字符串
- 禁止自定义 hash 算法；禁止大写；禁止分隔符

---

## 2. 日志与安全要求

### 2.1 日志级别

| 场景 | 级别 | 模板 / 约定 |
|------|------|------------|
| OSS 下载 / 图像处理 / 上传 / 数据库事务抛异常 | `Error` | `_logger.LogError(ex, "Failed to rotate image: RecordId={RecordId}, ImageIndex={ImageIndex}", id, imageIndex)` |
| 旧文件 `DeleteAsync(oldPath)` 失败 | 无（静默捕获） | 当前实现不记录日志（建议补充 Warning）；内联 try/catch 静默 |
| 正常成功路径 | 无 Info 日志 | 与 `ImageUploadDomainService` 其他方法风格一致 |
| 参数校验失败（记录不存在 / 索引越界 / 非法角度） | 无日志 | 业务预期内失败，不污染日志 |

### 2.2 禁止记录的内容

- **图片字节内容**：绝对不写入日志。
- **EXIF / 其他元数据**：本模块不解析，也不记录。

### 2.3 允许记录的内容

- `id` / `recordId`（Guid）
- `studentId`（字符串 ID）
- `imageIndex`（int）
- `oldPath` / `newPath`（OSS 路径，非敏感）
- `hash`（64 位 hex，不可逆）

### 2.4 安全要点

- **`GetByIdAndStudentIdAsync(id, studentId)` 强制过滤学生**：不会返回其他学生的记录，天然防止越权。
- **不对外暴露 `IImageFingerprintRepository` 的任何方法**：指纹维护在领域服务内部。
- **算法不可配置**：hash 固定 SHA256，图像处理固定 ImageSharp + JPEG，不接受调用方传入算法选项。
- **`rotation` 必须先规范化再校验**：避免传入 `int.MinValue` 等边界值引发的溢出。

---

## 3. 错误消息 / 返回约定

| 场景 | 返回值 | 是否抛异常 | 日志 |
|------|--------|-----------|------|
| 记录不存在 | `false` | 不 | 无 |
| imageIndex 越界 | `false` | 不 | 无 |
| rotation 非法（非 0/90/180/270） | `false` | 不 | 无 |
| rotation = 0 | `true` | 不 | 无 |
| OSS 下载 / 图像 / 上传异常 | `false` | 不（catch） | Error（带 RecordId / ImageIndex） |
| 数据库 `SaveChangesAsync` 异常 | `false` | 不（catch） | Error |
| 旧文件删除失败 | `true`（整体） | 不（内联 catch） | 无（静默捕获，建议补充 Warning） |
| 正常成功 | `true` | 不 | 无 |

**原则**：方法不直接抛出异常给调用者；调用方通过 `bool` 返回值判断成功与否。需要追踪具体原因时，读取日志（附带 `RecordId` 上下文）。

---

## 4. 测试工具要求

### 4.1 强制框架

| 用途 | 工具 |
|------|------|
| 测试框架 | **xUnit** |
| Mock | **Moq**（或同等 `NSubstitute`，保持与其他测试文件一致） |
| 覆盖率 | `coverlet.collector` / `XPlat Code Coverage` |
| 数据库集成 | **Testcontainers.PostgreSql**（首选）或 `Microsoft.EntityFrameworkCore.InMemory` |

### 4.2 测试分类 / 命名

- 所有旋转相关单元测试命名为 `ImageUploadDomainServiceRotationTests.cs`（或目录 `ImageUpload/Rotation/…`）
- 集成测试命名为 `ImageRotationIntegrationTests.cs`
- 通过 `--filter FullyQualifiedName~RotateUploadImageAsync` 可单独跑旋转路径
- 集成测试建议加 `[Trait("Category", "Integration")]`

### 4.3 图像数据准备

- **单元测试**：使用最小合法 JPEG（~130 字节，1×1 像素）；避免使用真实大图，减少测试时间与 flakiness。
- **集成测试**：可使用 4×4 / 8×8 固定内容 JPEG，便于对 hash 做"旋转前后不同"的断言。
- **禁止**：使用真实学生上传数据；所有输入均由测试代码生成或内联硬编码。

### 4.4 禁止事项

- 禁止在单元测试中直接 `new StudentDbContext` 或访问 DbSet（应通过仓储接口 mock）。
- 禁止直接调用 `private` 方法（`ComputeSha256Hash`、`BuildOssFolder`）；通过公开入口的副作用间接验证。
- 禁止使用真实 OSS 账号；所有 `IOssService` 调用由 mock 提供（可用 `new MemoryStream(validJpegBytes)` 模拟下载成功）。
- 禁止依赖时区或特定机器时间；`UpdatedAt` 用 5 秒区间断言。
- 禁止用 `[Fact(Skip = ...)]` 长期跳过；修复或删除。

---

## 5. 代码风格

### 5.1 一般性规则

- 缩进：**4 空格**，不使用 Tab
- 文件编码：**UTF-8 without BOM**
- 行尾：LF
- 大括号：独立一行（K&R / C# 默认风格）
- `namespace` 使用 C# 10+ 文件顶部命名空间形式
- `using` 分组：`System.*` → `Microsoft.*` → `SixLabors.*` → 本项目内部；组之间空行

### 5.2 可空性 / async

- `<Nullable>enable`；`studentId` 不接受 `null`；若外部传入 `null` 则 `GetByIdAndStudentIdAsync` 正常返回 null → 流程返回 `false`
- `ImageUploadRecordModel.ImagePaths` 初始化为 `new List<string>()`，永远不为 `null`
- 所有 I/O 调用返回 `Task<T>`，使用 `await`，**禁止** `.Result` / `.Wait()`
- 领域服务内部不单独加 `lock`；并发安全性由"数据库唯一索引 + 事务"兜底
- `SaveChangesAsync` **只调用一次**，提交"删除旧指纹 + 添加新指纹 + 更新记录"三类变更

### 5.3 区域 / 结构

- 建议在 `ImageUploadDomainService.cs` 中使用 `#region ImageRotation` 把旋转相关的私有辅助（若有）与 `RotateUploadImageAsync` 放入一个区域，便于阅读
- 方法顺序：公开入口 → 私有辅助 → 静态辅助（与当前代码风格一致）

### 5.4 注释

- **不写**"做了什么"类表面注释
- 在需要提醒陷阱处添加单行注释：例如 `// DeleteAsync 失败不回滚数据库事务`

### 5.5 结构一致性检查清单（Code Review 用）

- [ ] 角度规范化在 OSS 下载之前，避免无意义 I/O
- [ ] `rotation == 0` 直接 `return true`，无副作用
- [ ] `SaveChangesAsync` 仅调用一次（搜索文件中 `_unitOfWork.SaveChangesAsync` 的出现次数）
- [ ] 旧指纹删除 `RemoveByOssPathAsync(oldPath)` 在 `SaveChangesAsync` 之前
- [ ] 新指纹 `AddRangeAsync` 字段齐全：`Id`, `Hash`, `StudentId`, `UploadRecordId`, `ImageIndex`, `OssPath`, `CreatedAt`
- [ ] `record.ImagePaths[imageIndex] = newPath`、`record.UpdatedAt = DateTimeOffset.UtcNow`、`UpdateAsync(record)` 三者依次出现
- [ ] `newPath != oldPath` 条件下调用 `DeleteAsync(oldPath)`，且有 try/catch 静默
- [ ] 最外层 try/catch 覆盖 a~m 所有步骤；异常路径 `LogError` 并 `return false`
- [ ] 不修改 `record.Status`，不插入 `_analysisQueue.Enqueue` 等无关调用

---

## 6. 变更审批

- **`RotateUploadImageAsync` 方法签名**变更需同时更新 `02-SPEC.md`、`03-DESIGN.md` 并补测试。
- **加入新的依赖注入项**需要同步修改测试中 `_sut` 构造。
- **修改"旧文件删除失败是否回滚数据库事务"的决策**是重要的一致性变更，需单独评审。
- **允许的角度集合**目前为 {0, 90, 180, 270}；若要支持任意角度（如 45°），属于功能级变更，必须：新增 ImageSharp 处理逻辑、更新模型、补测试、更新 01-FEATURE / 02-SPEC / 03-DESIGN。
