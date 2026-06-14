# ruoyu.student — 服务级设计

> 本文档描述 `ruoyu.student` 的服务级架构和统一约束。
> 详细设计已下沉到 [modules/](../modules/) 各功能点文档中。
> 跨服务设计见 [Integration.md](./Integration.md)。

## 1. 分层架构

```text
+---------------------------------------------------+
|  Host (Ruoyu.Study.Student.Host)                  |
|  - ASP.NET Core gRPC 服务器                        |
|  - 依赖注入配置                                     |
|  - 后台 Worker：                                    |
|    - UploadAnalysisWorker（上传分析，仅 PostgreSQL） |
|    - FingerprintCleanupWorker（指纹清理，仅 PostgreSQL） |
|  - 健康检查                                         |
+---------------------------------------------------+
|  Service (Ruoyu.Study.Student.Service)            |
|  - gRPC 服务实现                                    |
|  - 请求/响应映射（手动映射）                        |
|  - 输入验证                                         |
+---------------------------------------------------+
|  Domain (Ruoyu.Study.Student.Domain)              |
|  - 领域模型                                         |
|  - 领域服务 (业务逻辑)                               |
|  - 仓储接口                                         |
+---------------------------------------------------+
|  Database (Ruoyu.Study.Student.Database)          |
|  - Entity Framework Core DbContext                 |
|  - 实体配置                                         |
|  - 仓储实现                                         |
|  - 工作单元                                         |
+---------------------------------------------------+
|  Contract (Ruoyu.Study.Student.Contract)          |
|  - Protocol Buffer 定义                             |
|  - 共享 DTO 和枚举                                  |
+---------------------------------------------------+
|  Components (Ruoyu.Study.Student.Components)      |
|  - 共享组件（依赖 Ruoyu.Study.Common）              |
+---------------------------------------------------+
```

## 2. 项目依赖关系

```text
Host --> Service --> Domain --> Contract
 |       |          |
 |       |          v
 |       +----> Database --> Domain --> Contract
 |                  |
 |                  v
 +----------> Components --> Ruoyu.Study.Common
```

## 3. 职责划分

| 项目 | 职责 |
|------|------|
| Contract | 定义 gRPC 契约、消息类型和枚举，供所有层引用 |
| Domain | 定义领域模型、业务逻辑和仓储接口，不依赖具体技术实现 |
| Database | 实现仓储接口，提供 EF Core 和 PostgreSQL 的数据访问 |
| Service | 实现 gRPC 服务，处理请求映射、验证并调用领域服务 |
| Host | 应用程序入口，配置依赖注入、中间件、后台 Worker 和启动服务 |
| Components | 共享组件，依赖 Ruoyu.Study.Common，提供跨项目复用能力 |

## 4. gRPC 服务概览

本服务定义两个 gRPC 服务：

### StudentLearningGrpcService

学习端服务：面向 user_portal、teacher_portal 和 mistake 服务。详细契约见 [student.proto](../../src/Contract/Protos/student.proto)。

主要能力：上传图片、查询记录、删除记录、移除图片、旋转图片、标记退回（MarkUploadRecordAsReturned）、标记审核中（MarkUploadRecordUnderReview）、图片暂存（StageImage）、预签名 URL（GetPresignedUrl，支持缩略图生成）、图片迁移（MigrateImagesToMistake）等。

> **GetPresignedUrl 缩略图支持**：当 `size` 参数不为空且不为 `full` 时，生成缩略图。尺寸映射：full=原图, medium=800px, small=400px, thumbnail=200px；缩放模式：ResizeMode.Max（保持宽高比，长边不超过指定像素）；缩略图与原图同目录，路径格式 `{dirname}/{stem}_{size}.jpg`（示例：原图 `uploads/2025/06/14/abc/image.jpg` → 缩略图 `uploads/2025/06/14/abc/image_small.jpg`）；缓存命中直接返回预签名 URL，缓存未命中则下载原图 → SixLabors.ImageSharp 缩放 → 上传到 OSS → 返回预签名 URL；降级策略：缩略图生成失败时返回原图 URL + Warning 日志。路径前缀校验仅允许 `uploads/` 和 `mistakes/`。缩略图生成逻辑使用 `ThumbnailHelper.GetOrGenerateThumbnailAsync`，`GetThumbnailPath` 私有方法已删除改用 `ThumbnailHelper.GetThumbnailPath`。`IOssService.DeleteAsync` 自动清理关联缩略图。Student 启动时清理 `uploads/thumbnails/` 下的旧缩略图（一次性迁移）。

> **OSS 代理模式**：Student 服务作为 OSS 代理，BFF 层（User/Teacher Portal）不持有 OSS 凭证。StageImage 替代 BFF 直接上传 OSS，GetPresignedUrl 替代 BFF 直接下载图片，MigrateImagesToMistake 替代 Mistake 服务直接操作 OSS。

> **UnderReview 状态锁定**：当 UploadRecord 处于 UnderReview 状态时，学生端操作（删除记录、移除图片、追加图片）被阻止，防止学生修改正在被教师审核的记录。

### StudentManagementGrpcService

管理端服务：仅供 admin_portal 调用。详细契约见 [student.proto](../../src/Contract/Protos/student.proto)。

主要能力：学生 CRUD、用户关联管理、开放学科管理、OSS 数据查询、VL 分析调试、完成上传审核标记为审核中（AdminCompleteUploadReviewAsUnderReview）等。

## 5. 数据模型概览

数据库事实源见 [database/](../database/README.md)。以下仅列出核心实体：

| 实体 | 说明 | 详细文档 |
|------|------|----------|
| student_profile | 学生档案 | [database/tables/student_profile.md](../database/tables/student_profile.md) |
| student_user_mapping | 学生与 Identity 账户映射 | [database/tables/student_user_mapping.md](../database/tables/student_user_mapping.md) |
| student_open_subjects | 学生开放学科 | [database/tables/student_open_subjects.md](../database/tables/student_open_subjects.md) |
| image_upload_record | 图片上传记录 | [database/tables/image_upload_record.md](../database/tables/image_upload_record.md) |
| image_fingerprint | 图片指纹 | [database/tables/image_fingerprint.md](../database/tables/image_fingerprint.md) |

## 6. 技术栈

| 组件 | 技术 | 版本 |
|------|------|------|
| 框架 | .NET | 8.0 |
| 通信 | gRPC (ASP.NET Core) | 2.62.0 |
| ORM | Entity Framework Core | 8.0.11 |
| 数据库 | PostgreSQL（生产）/ SQLite（开发/测试） | (通过 Npgsql 8.0.11 / Microsoft.Data.Sqlite) |
| 映射 | 手动映射（MapToDto / MapToUploadRecordDto） | - |
| 图片处理 | SixLabors.ImageSharp | 3.1.5 |
| 测试 | xUnit + Moq | 2.6.6 |

## 7. 数据库双模式

本服务支持 PostgreSQL 和 SQLite 双数据库模式，由连接字符串自动判断：

- 连接字符串包含 `Host=` 或 `Server=` → 使用 PostgreSQL（Npgsql）
- 否则 → 使用 SQLite（默认路径 `data/sqlite/ruoyu_study_student.db`）

**PostgreSQL 独有功能**：
- `UploadAnalysisWorker`：仅在 PostgreSQL 模式下注册
- `FingerprintCleanupWorker`：仅在 PostgreSQL 模式下注册

**SQLite 模式限制**：
- 不启动上传分析 Worker
- 不启动指纹清理 Worker
- VL 分析器未配置时，上传记录直接标记为 UnderReview

## 8. 本文档边界

本文件只保留服务级架构和统一约束。以下内容已下沉：

- 详细数据模型 → [database/](../database/README.md)
- 上传分析流程 → [modules/VlImageAnalysis/](../modules/VlImageAnalysis/)
- 图片迁移与清理 → [modules/ImageUpload/](../modules/ImageUpload/)
- gRPC 消息类型细节 → [student.proto](../../src/Contract/Protos/student.proto)
- 跨服务边界 → [Integration.md](./Integration.md)
