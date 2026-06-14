# OSS 架构改造方案

> 本文档是 OSS 层架构改造的完整方案，供实施参考。改造完成后本文件可归档或删除。

## 一、改造目标

1. **BFF 层去除 OSS 凭证** — User/Teacher Portal 不再直接操作 OSS；Admin Portal 仅保留审计所需的只读凭证
2. **路径空间隔离** — 每个后端服务只操作自己的路径前缀，禁止跨服务直接操作
3. **图片读取走预签名 URL** — 后端服务生成预签名 URL，BFF 返回重定向或 URL 给前端
4. **Admin 业务逻辑自治** — Admin 特有的业务逻辑放在 Admin Portal 后端，其他业务服务不包含 Admin 专用接口

## 二、当前问题全景

| 服务 | 当前 OSS 操作 | 问题 |
|------|-------------|------|
| **User Portal** | 暂存上传(staging)、图片读取+缩略图 | BFF 直接操作 OSS，持有凭证 |
| **Teacher Portal** | 图片读取+缩略图 | BFF 只读操作 OSS，但仍持有凭证 |
| **Admin Portal** | 图片读取、图片迁移(uploads→mistakes)、OSS 审计 | BFF 直接操作 OSS，持有凭证；部分审计已走 gRPC |
| **Mistake** | 审核时 CopyObject(`uploads/`→`mistakes/`)、DeleteObject + 1 个 Admin 专用 gRPC 接口 | 跨服务操作 Student 的 `uploads/` 路径；承载了 Admin 审计逻辑 |
| **Student** | 上传、指纹去重、旋转、清理 + 10 个 Admin 专用 gRPC 接口 | 承载了 Admin 特有业务逻辑 |
| **QuestionBank** | 上传/读取/删除题目图片 | 正常（自己的路径空间） |
| **DocRetrieval** | 文档上传/下载 | 正常（自己的路径空间） |

### OSS 路径空间现状

| 路径前缀 | 归属服务 | 说明 |
|----------|---------|------|
| `uploads/staging/` | User Portal（暂存） | 前端上传暂存，尚未提交 |
| `uploads/student-x/` | Student 服务 | 已提交的上传记录图片 |
| `mistakes/student-x/` | Mistake 服务 | 审核通过后从 uploads 迁移过来的错题图片 |
| `questions/` | QuestionBank | 题目图片 |
| `documents/` | DocRetrieval | 文档文件 |

所有服务共享同一个 bucket (`ruoyu-study`)，同一套凭证 (`seaweedfs_admin`)。

### Student 服务中的 Admin 专用接口

当前 `StudentManagementGrpcService` 包含 10 个 Admin 专用接口：

| 接口 | 性质 | Admin 特有？ | 改造方向 |
|------|------|-------------|---------|
| `ListOssObjects` | OSS 浏览 | 是 | 移至 Admin Portal 后端（直接读 OSS） |
| `GetRegisteredOssPaths` | 上传记录路径聚合 | 是 | 移至 Admin Portal 后端（调用通用 gRPC 获取数据后聚合） |
| `DeleteOssObject` | 删除 OSS 对象 + 指纹 | 是 | 移至 Admin Portal 后端（调用通用 gRPC 删除指纹 + 直接删 OSS） |
| `MoveOssObject` | 移动 OSS 对象 | 是 | 移至 Admin Portal 后端（直接操作 OSS） |
| `GetAllUploadRecords` | 管理端查看全部上传记录 | 是 | 移至 Admin Portal 后端（调用通用分页查询后聚合） |
| `AdminDeleteUploadRecord` | 管理端删除上传记录 | 是 | 移至 Admin Portal 后端（调用通用删除接口） |
| `AdminResetUploadRecordStatus` | 管理端重置状态 | 是 | 移至 Admin Portal 后端（调用通用重置接口） |
| `AdminRemoveImageFromRecord` | 管理端移除图片 | 是 | 移至 Admin Portal 后端（调用通用移除接口） |
| `AdminCompleteUploadReviewAsUnderReview` | 管理端完成审核 | 是 | 移至 Admin Portal 后端（调用通用接口） |
| `AnalyzeUploadRecord` | VL 分析调试 | 是 | 移至 Admin Portal 后端（调用通用分析接口） |

> 通用 gRPC 接口（Student CRUD、Account Management、Open Subjects、Upload Record 基础 CRUD）不是 Admin 特有的，保留在 Student 服务中。

### Mistake 服务中的 Admin 专用接口

当前 `MistakeGrpcService` 包含 1 个 Admin 专用接口：

| 接口 | 性质 | Admin 特有？ | 改造方向 |
|------|------|-------------|---------|
| `GetAllReferencedImagePaths` | 遍历所有错题条目图片路径并去重 | 是 | 移至 Admin Portal 后端（调用通用 gRPC 分页获取错题列表后自行聚合路径） |

> 该接口唯一调用者是 Admin Portal 的 `OssAuditWorker`，用于 OSS 僵尸文件审计。改造后 Admin Portal 后端通过 Mistake 通用 gRPC 分页遍历错题条目，自行提取和聚合图片路径。

### 无 Admin 专用接口的服务

| 服务 | 说明 |
|------|------|
| Homework | 无 Admin 专用接口 |
| QuestionBank | 无 Admin 专用接口 |
| Vocabulary | 无 Admin 专用接口 |
| DocRetrieval | 自包含的 `/admin/documents/*` HTTP 管理接口，Admin Portal 未调用，属于服务自身管理能力，维持现状 |
| Identity | 无 Admin 专用接口 |

## 三、分阶段改造计划

### 阶段 1：后端服务新增通用 gRPC 接口（不改现有行为）

#### Student 服务 — 新增 3 个通用 gRPC 方法

文件：`src/services/ruoyu.student/src/Contract/Protos/student.proto`

```protobuf
// StudentLearningGrpcService 新增
rpc UploadStagingImage(StageImageRequest) returns (UploadStagingImageResponse);
rpc GetPresignedUrl(GetPresignedUrlRequest) returns (PresignedUrlResponse);
rpc MigrateToMistake(MigrateToMistakeRequest) returns (MigrateToMistakeResponse);

message StageImageRequest {
  string student_id = 1;
  bytes image_data = 2;
  string content_type = 3;
}

message UploadStagingImageResponse {
  bool success = 1;
  string error_message = 2;
  string staging_path = 3;  // uploads/staging/{partId}/upload.jpg
}

message GetPresignedUrlRequest {
  string object_path = 1;
  int32 expiry_seconds = 2;  // 默认 3600
  string size = 3;           // full/small/thumbnail/medium
}

message PresignedUrlResponse {
  string url = 1;
  int32 expiry_seconds = 2;
}

message MigrateToMistakeRequest {
  repeated string source_paths = 1;  // uploads/ 下的路径
}

message MigrateImageResult {
  string source_path = 1;
  string new_path = 2;      // mistakes/ 下的新路径
  bool success = 3;
  string error_message = 4;
}

message MigrateToMistakeResponse {
  repeated MigrateImageResult results = 1;
}
```

需要修改的文件：

| 文件 | 变更 |
|------|------|
| `student.proto` | 新增上述 message 和 rpc |
| `StudentLearningGrpcServiceImpl.cs` | 实现 `UploadStagingImage`（从 User Portal 迁移暂存逻辑）、`GetPresignedUrl`、`MigrateToMistake` |

#### Mistake 服务 — 新增 1 个通用 gRPC 方法

文件：`src/services/ruoyu.mistake/src/Contract/Protos/mistake.proto`

```protobuf
// MistakeGrpcService 新增
rpc GetPresignedUrl(GetPresignedUrlRequest) returns (PresignedUrlResponse);

message GetPresignedUrlRequest {
  string object_path = 1;
  int32 expiry_seconds = 2;
}

message PresignedUrlResponse {
  string url = 1;
  int32 expiry_seconds = 2;
}
```

需要修改的文件：

| 文件 | 变更 |
|------|------|
| `mistake.proto` | 新增上述 message 和 rpc |
| `MistakeServiceImpl.cs` | 实现 `GetPresignedUrl` |

### 阶段 2：Mistake 去除跨服务路径操作

当前 Mistake 审核通过时直接 `CopyObject(uploads/xxx → mistakes/xxx)` + `DeleteObject(uploads/xxx)`，这是跨服务操作 Student 的路径。

改造方式：Mistake 调用 Student gRPC `MigrateToMistake`。

需要修改的文件：

| 文件 | 变更 |
|------|------|
| `MistakeServiceImpl.cs` | `ReviewMistakeItem` 中将 `_ossService.CopyObjectAsync/DeleteAsync` 替换为调用 Student gRPC `MigrateToMistake` |
| `MistakeServiceImpl.cs` | `CompleteUploadReview` 中同上 |

### 阶段 3：User/Teacher Portal 去除 IOssService 依赖

#### User Portal — 改动最大

| 文件 | 变更 |
|------|------|
| `Controllers/ImageController.cs` | `UploadPart`：改为调用 Student gRPC `UploadStagingImage`；`GetImage`：改为调用 Student/Mistake gRPC `GetPresignedUrl` 后返回 Redirect；移除 `IOssService` 依赖 |
| `Program.cs` | 移除 `IOssService`/`S3OssService` 注册 |
| `start.sh` | 移除 `OSS_ENDPOINT`/`OSS_ACCESS_KEY`/`OSS_SECRET_KEY`/`OSS_BUCKET_NAME` 4 个环境变量 |
| `appsettings.json` | 移除 `Oss` 配置节 |

#### Teacher Portal

| 文件 | 变更 |
|------|------|
| `Controllers/ImageController.cs` | `GetImage`：根据路径前缀判断调用 Student 还是 Mistake gRPC `GetPresignedUrl`，返回 Redirect；移除 `IOssService`/`ThumbnailService` 依赖 |
| `Program.cs` | 移除 `IOssService`/`S3OssService` 注册 |
| `start.sh` | 移除 OSS 环境变量 |
| `ThumbnailService.cs` | 移除或改为后端服务端实现 |

### 阶段 4：Admin Portal 业务逻辑自治

**核心原则：Admin 特有的业务逻辑放在 Admin Portal 后端，其他业务服务不包含 Admin 专用接口。**

#### 4.1 Admin Portal 后端保留只读 IOssService

Admin Portal 的 OSS 审计功能需要直接浏览 OSS 对象列表，这是 Admin 特有能力，不应要求其他服务提供专用接口。Admin Portal 后端保留 `IOssService`，但权限降级为只读（仅 `ListObjects`、`Download`、`GetPresignedUrl`、`ObjectExists`）。

| 操作 | 方式 | 说明 |
|------|------|------|
| 浏览 OSS 对象列表 | Admin 直接读 OSS | `ListOssObjects` 不再走 Student gRPC |
| 查看图片 | 调用 Student/Mistake gRPC `GetPresignedUrl` | 同其他 Portal |
| 删除僵尸文件 | Admin 直接删 OSS + 调用通用 gRPC 清理指纹 | `DeleteOssObject` 不再走 Student gRPC |
| 移动 OSS 对象 | Admin 直接操作 OSS | `MoveOssObject` 不再走 Student gRPC |
| 图片迁移(uploads→mistakes) | 调用 Student gRPC `MigrateToMistake` | 迁移涉及 Student 路径空间，必须走 gRPC |

#### 4.2 从 Student 服务移除 Admin 专用 gRPC 接口

从 `StudentManagementGrpcService` 中移除以下 9 个接口：

**直接移除（Admin 自行实现）：**

| 接口 | 替代方案 |
|------|---------|
| `ListOssObjects` | Admin Portal 后端直接调用 `IOssService.ListObjectsAsync` |
| `GetRegisteredOssPaths` | Admin Portal 后端调用通用 `GetUploadRecords` 后聚合路径 |
| `DeleteOssObject` | Admin Portal 后端直接调用 `IOssService.DeleteAsync` + 通用 gRPC 清理指纹 |
| `MoveOssObject` | Admin Portal 后端直接调用 `IOssService.CopyObjectAsync` + `DeleteAsync` |
| `GetAllUploadRecords` | Admin Portal 后端调用通用 `GetUploadRecords` 分页查询 |
| `AdminDeleteUploadRecord` | Admin Portal 后端调用通用 `DeleteUploadRecord` |
| `AdminResetUploadRecordStatus` | Admin Portal 后端调用通用 `ResetUploadRecordStatus` |
| `AdminRemoveImageFromRecord` | Admin Portal 后端调用通用 `RemoveImageFromRecord` |
| `AdminCompleteUploadReviewAsUnderReview` | Admin Portal 后端调用通用 `MarkUploadRecordUnderReview` |
| `AnalyzeUploadRecord` | Admin Portal 后端调用通用 `UploadImages` 相关接口或新增通用分析接口 |

**需要 Student 服务补充的通用接口：**

当前 `Admin*` 系列接口与通用接口的区别主要在于：通用接口要求 `student_id` 参数做权限校验，而 Admin 接口不需要。改造后 Admin Portal 后端通过管理端身份调用通用接口，Student 服务需确保通用接口在管理端调用场景下可用（例如接受管理员身份而非仅学生身份）。

如果某些通用接口当前不支持管理端调用，需要在 Student 服务补充少量通用能力（不是 Admin 专用接口），例如：

```protobuf
// 通用接口补充（非 Admin 专用，任何授权调用方均可使用）
rpc GetUploadRecordByAdmin(IdRequest) returns (UploadRecordDto);
// 允许管理端按 recordId 直接查询，无需 studentId
```

#### 4.3 Admin Portal 后端改造

| 文件 | 变更 |
|------|------|
| `Controllers/ImageController.cs` | `GetImage`：调用 Student/Mistake gRPC `GetPresignedUrl`，返回 Redirect |
| `Controllers/OssUploadRecordController.cs` | `GetImage`：同上；其余接口改用通用 gRPC + 直接 OSS 操作 |
| `Controllers/MistakeController.cs` | `MigrateImages`：改用 Student gRPC `MigrateToMistake`；移除 `IOssService` 的 CopyObject/Delete |
| `Controllers/OssAuditController.cs` | 保持不变（已通过 gRPC 调用，后续可改为直接读 OSS） |
| `Services/OssAuditWorker.cs` | `ListOssObjectsPaged` 改为直接调用 `IOssService.ListObjectsAsync`；`GetRegisteredOssPaths` 改为调用通用 gRPC 聚合 |
| `Program.cs` | 保留 `IOssService` 注册（只读权限），移除写权限相关配置 |
| `start.sh` | 保留 OSS 环境变量（审计需要），但凭证降级为只读 |

#### 4.4 Student 服务清理

| 文件 | 变更 |
|------|------|
| `student.proto` | 从 `StudentManagementGrpcService` 移除 9 个 Admin 专用接口 |
| `StudentManagementGrpcServiceImpl.cs` | 移除对应实现代码 |
| `Program.cs` | 清理相关 DI 注册（如有） |

### 阶段 5：缩略图方案

当前 User Portal 和 Teacher Portal 的 `GetImage` 支持按 `size` 参数生成缩略图。改为预签名 URL 后有三种方案：

| 方案 | 优点 | 缺点 |
|------|------|------|
| **A: 后端服务生成缩略图** | 前端无感知，兼容现有调用 | 后端服务需要加缩略图逻辑，图片仍需经过服务 |
| **B: 前端直接用原图 URL + CSS 缩放** | 最简单，后端只返回预签名 URL | 带宽浪费，体验差 |
| **C: CDN/边缘缩放** | 性能最优，后端零负担 | 需要 CDN 支持（SeaweedFS 不原生支持） |

**推荐方案 A**：Student/Mistake 服务新增 `GetImageWithThumbnail` gRPC 方法，服务端生成缩略图后上传到 OSS 的 `thumbnails/` 路径，返回预签名 URL。首次请求生成，后续直接返回缓存 URL。

## 四、改造后的架构

```
前端(Vue)
  │
  │ 上传图片
  ▼
User Portal (BFF, 无 OSS 凭证)
  │
  │ gRPC: UploadStagingImage
  ▼
Student Service ──→ OSS (uploads/staging/)
  │
  │ gRPC: UploadImagesByPaths (commit)
  ▼
Student Service ──→ OSS (uploads/student-x/)

  │ 审核通过
  ▼
Mistake Service
  │ gRPC: MigrateToMistake
  ▼
Student Service ──→ OSS (uploads/ → mistakes/)

  │ 查看图片（User/Teacher Portal）
  ▼
User/Teacher Portal (BFF, 无 OSS 凭证)
  │ gRPC: GetPresignedUrl
  ▼
Student/Mistake Service ──→ 生成预签名 URL
  │
  ▼
前端 ← 预签名 URL ← BFF (302 Redirect)
前端 ──→ 直接从 OSS 下载

  │ Admin 审计/运维
  ▼
Admin Portal (BFF, 只读 OSS 凭证)
  │
  ├── OSS 审计：直接读 OSS (ListObjects) + 通用 gRPC (获取引用路径)
  ├── 僵尸清理：直接删 OSS + 通用 gRPC (清理指纹)
  ├── 图片迁移：Student gRPC MigrateToMistake
  └── 图片查看：Student/Mistake gRPC GetPresignedUrl
```

## 五、改造影响汇总

| 服务 | 新增 gRPC 接口 | 移除 | 修改文件数 |
|------|---------------|------|-----------|
| Student | `UploadStagingImage`、`GetPresignedUrl`、`MigrateToMistake` | 9 个 Admin 专用接口 | ~6 |
| Mistake | `GetPresignedUrl` | 移除直接 OSS 操作 | ~3 |
| User Portal | — | 移除 `IOssService`、`ThumbnailService`、OSS 配置 | ~4 |
| Teacher Portal | — | 移除 `IOssService`、`ThumbnailService`、OSS 配置 | ~4 |
| Admin Portal | — | `IOssService` 降级为只读；移除 CopyObject/Delete 直接调用 | ~6 |
| ruoyu.common | — | `IOssService` 接口不变 | 0 |

**总计约 23 个文件需要修改，建议按阶段 1→2→3→4→5 顺序实施，每个阶段可独立部署验证。**

## 六、路径空间隔离规则（改造后）

| 路径前缀 | 归属服务 | 允许操作 |
|----------|---------|---------|
| `uploads/` | Student | 读写 |
| `mistakes/` | Student（迁移）、Mistake（引用） | Student 写，Mistake 只读路径引用 |
| `questions/` | QuestionBank | 读写 |
| `documents/` | DocRetrieval | 读写 |
| `thumbnails/` | Student、Mistake | 写（缩略图缓存） |

**跨服务操作规则：**
- Mistake 需要迁移图片时，必须通过 Student gRPC `MigrateToMistake` 接口，禁止直接操作 `uploads/` 路径
- User/Teacher Portal 需要读取图片时，必须通过后端服务的 `GetPresignedUrl` 接口，禁止直接访问 OSS
- Admin Portal 审计浏览可直接读 OSS，但删除/移动操作需配合通用 gRPC 清理关联数据

## 七、Admin Portal OSS 凭证权限规则

| 操作 | 权限 | 说明 |
|------|------|------|
| `ListObjects` | 只读 | 审计浏览 |
| `Download` | 只读 | 图片查看（改造后走预签名 URL，此权限可后续移除） |
| `GetPresignedUrl` | 只读 | 生成预签名 URL |
| `ObjectExists` | 只读 | 审计校验 |
| `Delete` | 写 | 僵尸文件清理 |
| `CopyObject` | 写 | 迁移辅助 |

> 理想状态下 Admin Portal 只需只读凭证，删除和迁移走 gRPC。但当前 `DeleteOssObject` 需要同时删 OSS 文件和指纹数据，如果指纹清理走 gRPC 而 OSS 删除也走 gRPC（Student 服务代删），则 Admin 可完全去除写凭证。此为后续优化方向。

## 八、改造后目标结果

### 8.1 各服务最终接口清单

#### Student 服务

| gRPC 服务 | 接口 | 说明 |
|-----------|------|------|
| `StudentLearningGrpcService` | 现有通用接口（保留） | Student CRUD、Account Management、Open Subjects、Upload Record 基础 CRUD |
| `StudentLearningGrpcService` | `UploadStagingImage` | **新增** — 接收 BFF 暂存上传 |
| `StudentLearningGrpcService` | `GetPresignedUrl` | **新增** — 生成预签名 URL |
| `StudentLearningGrpcService` | `MigrateToMistake` | **新增** — 迁移图片到 mistakes 路径 |
| ~~`StudentManagementGrpcService`~~ | ~~10 个 Admin 专用接口~~ | **移除** — 全部迁移至 Admin Portal 后端 |

> 改造后 `StudentManagementGrpcService` 整体移除。Student 服务不再包含任何 Admin 专用接口。

#### Mistake 服务

| gRPC 服务 | 接口 | 说明 |
|-----------|------|------|
| `MistakeGrpcService` | 现有通用接口（保留） | 错题 CRUD、审核工作流、处理日志 |
| `MistakeGrpcService` | `GetPresignedUrl` | **新增** — 生成预签名 URL |
| ~~`MistakeGrpcService`~~ | ~~`GetAllReferencedImagePaths`~~ | **移除** — 迁移至 Admin Portal 后端 |

> 改造后 Mistake 不再直接操作 OSS（CopyObject/Delete），图片迁移通过 Student gRPC 完成。

#### User Portal

| 变更 | 说明 |
|------|------|
| 移除 `IOssService` 依赖 | 不再持有 OSS 凭证 |
| 移除 `ThumbnailService` | 缩略图由后端服务生成 |
| `ImageController.UploadPart` | 改为调用 Student gRPC `UploadStagingImage` |
| `ImageController.GetImage` | 改为调用 Student/Mistake gRPC `GetPresignedUrl`，返回 302 Redirect |
| 移除 OSS 环境变量 | `start.sh` 中 4 个 OSS_* 变量移除 |

#### Teacher Portal

| 变更 | 说明 |
|------|------|
| 移除 `IOssService` 依赖 | 不再持有 OSS 凭证 |
| 移除 `ThumbnailService` | 缩略图由后端服务生成 |
| `ImageController.GetImage` | 改为调用 Student/Mistake gRPC `GetPresignedUrl`，返回 302 Redirect |
| 移除 OSS 环境变量 | `start.sh` 中 OSS_* 变量移除 |

#### Admin Portal

| 变更 | 说明 |
|------|------|
| 保留 `IOssService`（权限降级） | 仅保留审计所需操作：ListObjects、Download、GetPresignedUrl、ObjectExists、Delete（僵尸清理）、CopyObject（迁移辅助） |
| `ImageController.GetImage` | 改为调用 Student/Mistake gRPC `GetPresignedUrl`，返回 302 Redirect |
| `MistakeController.MigrateImages` | 改为调用 Student gRPC `MigrateToMistake` |
| `OssAuditWorker` | `ListOssObjectsPaged` 改为直接读 OSS；`GetRegisteredOssPaths` 改为调用通用 gRPC 聚合；Mistake 路径聚合改为调用通用 gRPC 分页遍历 |
| `OssUploadRecordController` | 改为调用通用 gRPC + 直接 OSS 操作 |
| 新增路径聚合逻辑 | 从 Student/Mistake 通用 gRPC 分页获取数据后，在 Admin Portal 后端自行聚合图片路径 |

#### 其他服务（无变更）

| 服务 | 说明 |
|------|------|
| Homework | 无 OSS 操作，无变更 |
| QuestionBank | 自治的 OSS 操作，无变更 |
| Vocabulary | 无 OSS 操作，无变更 |
| DocRetrieval | 自包含的 `/admin/documents/*` 管理接口，维持现状 |
| Identity | 无 OSS 操作，无变更 |
| ruoyu.common | `IOssService` 接口不变 |

### 8.2 OSS 凭证最终分布

| 服务 | 持有凭证 | 权限 | 用途 |
|------|---------|------|------|
| Student | 是 | 读写（`uploads/`、`mistakes/`、`thumbnails/`） | 图片上传、迁移、缩略图 |
| Mistake | 是 | 无（通过 Student gRPC 间接操作） | — |
| QuestionBank | 是 | 读写（`questions/`） | 题目图片 |
| DocRetrieval | 是 | 读写（`documents/`） | 文档文件 |
| User Portal | **否** | — | 通过 gRPC 代理 |
| Teacher Portal | **否** | — | 通过 gRPC 代理 |
| Admin Portal | 是 | 只读 + 有限写（僵尸清理、迁移辅助） | 审计浏览 |

> 改造前 7 个服务持有 OSS 凭证 → 改造后 4 个服务持有（Student、QuestionBank、DocRetrieval、Admin Portal），3 个 BFF 层完全去除。

### 8.3 跨服务调用最终状态

| 调用方 | 被调用方 | 接口 | 用途 |
|--------|----------|------|------|
| User Portal | Student | `UploadStagingImage` | 图片暂存上传 |
| User Portal | Student/Mistake | `GetPresignedUrl` | 图片读取 |
| Teacher Portal | Student/Mistake | `GetPresignedUrl` | 图片读取 |
| Admin Portal | Student | `MigrateToMistake` | 图片迁移 |
| Admin Portal | Student/Mistake | `GetPresignedUrl` | 图片读取 |
| Admin Portal | Student | 通用 CRUD 接口 | 上传记录管理 |
| Admin Portal | Mistake | 通用 CRUD 接口 | 错题路径聚合 |
| Mistake | Student | `MigrateToMistake` | 审核通过时迁移图片 |

> 改造前：Mistake 直接操作 Student 的 OSS 路径（CopyObject/Delete），3 个 BFF 直接操作 OSS。
> 改造后：所有跨服务操作通过 gRPC，BFF 层不再直接操作 OSS。

### 8.4 验证清单

| # | 验证项 | 验证方式 |
|---|--------|---------|
| 1 | User Portal 代码中无 `IOssService` 引用 | `grep -r "IOssService" src/user_portal/` 无结果 |
| 2 | Teacher Portal 代码中无 `IOssService` 引用 | `grep -r "IOssService" src/teacher_portal/` 无结果 |
| 3 | Admin Portal 代码中无 `CopyObjectAsync`/`DeleteAsync` 直接调用（指纹清理除外） | `grep -r "CopyObjectAsync\|DeleteAsync" src/admin_portal/` 仅在审计清理逻辑中 |
| 4 | Student 服务无 `StudentManagementGrpcService` | `grep -r "StudentManagementGrpcService" src/services/ruoyu.student/` 无结果 |
| 5 | Mistake 服务无 `GetAllReferencedImagePaths` | `grep -r "GetAllReferencedImagePaths" src/services/ruoyu.mistake/` 无结果 |
| 6 | Mistake 服务无 `CopyObjectAsync`/`DeleteAsync` | `grep -r "CopyObjectAsync\|DeleteAsync" src/services/ruoyu.mistake/` 无结果 |
| 7 | 图片上传端到端可用 | 前端上传 → User Portal → Student gRPC → OSS |
| 8 | 图片读取端到端可用 | 前端请求 → BFF → gRPC GetPresignedUrl → 302 Redirect → OSS |
| 9 | 错题审核迁移端到端可用 | Teacher 审核 → Mistake → Student gRPC MigrateToMistake → OSS |
| 10 | Admin OSS 审计可用 | Admin Portal → 直接读 OSS + 通用 gRPC 聚合路径 |
| 11 | 所有现有 UT 通过 | `dotnet test` 各服务 |
| 12 | E2E 测试通过 | `tests/integration/e2e/` 全部通过 |
