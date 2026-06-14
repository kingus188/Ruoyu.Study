# OSS 架构改造 Spec

## Why

当前 7 个服务直接持有 OSS 凭证操作同一个 bucket，BFF 层（User/Teacher/Admin Portal）绕过后端服务直接操作 OSS，Mistake 跨服务操作 Student 的路径空间，Student/Mistake 承载了 Admin 专用业务逻辑接口。这导致凭证泄露风险、数据一致性隐患、职责边界模糊。

## What Changes

- **Student 服务新增 3 个通用 gRPC 接口**：`StageImage`、`GetPresignedUrl`、`MigrateToMistake`
- **Mistake 服务新增 1 个通用 gRPC 接口**：`GetPresignedUrl`
- **Mistake 去除直接 OSS 操作**：审核迁移改为调用 Student gRPC `MigrateToMistake`
- **User Portal 去除 IOssService**：图片上传/读取改为调用 Student/Mistake gRPC
- **Teacher Portal 去除 IOssService**：图片读取改为调用 Student/Mistake gRPC
- **Admin Portal 业务逻辑自治**：IOssService 降级为只读+有限写；从 Student 移除 10 个 Admin 专用 gRPC 接口；从 Mistake 移除 1 个 Admin 专用 gRPC 接口；Admin 自行实现路径聚合和 OSS 审计
- **缩略图方案**：后端服务生成缩略图并缓存到 OSS `thumbnails/` 路径，返回预签名 URL
- **BREAKING**：`StudentManagementGrpcService` 整体移除
- **BREAKING**：`MistakeGrpcService.GetAllReferencedImagePaths` 移除
- **BREAKING**：User/Teacher Portal 不再接受 OSS 相关环境变量

## Impact

- Affected specs: Student 服务 proto 定义、Mistake 服务 proto 定义、3 个 Portal 的 DI 配置和 Controller、Admin Portal 审计逻辑
- Affected code: `src/services/ruoyu.student/`、`src/services/ruoyu.mistake/`、`src/user_portal/`、`src/teacher_portal/`、`src/admin_portal/`
- Affected docs: 各子项目 `docs/` 下的开发文档、集成文档、数据库文档

## ADDED Requirements

### Requirement: Student 服务新增通用图片操作接口

Student 服务 SHALL 提供 3 个通用 gRPC 接口：

1. `UploadStagingImage` — 接收 BFF 层的图片暂存上传请求，写入 `uploads/staging/` 路径
2. `GetPresignedImageUrl` — 根据对象路径和尺寸参数生成预签名 URL，支持 `full/small/thumbnail/medium`
3. `MigrateToMistake` — 将 `uploads/` 下的图片迁移到 `mistakes/` 路径，返回新旧路径映射

#### Scenario: BFF 暂存上传图片
- **WHEN** User Portal 调用 `UploadStagingImage` 传入 student_id、image_data、content_type
- **THEN** Student 服务将图片写入 `uploads/staging/{partId}/upload.jpg`，返回 staging_path

#### Scenario: 生成预签名 URL
- **WHEN** BFF 调用 `GetPresignedImageUrl` 传入 object_path、expiry_seconds、size
- **THEN** Student 服务生成对应路径的预签名 URL 并返回

#### Scenario: 迁移图片到 mistakes
- **WHEN** Mistake 服务或 Admin Portal 调用 `MigrateToMistake` 传入 source_paths
- **THEN** Student 服务将每个源文件 CopyObject 到 `mistakes/` 路径，DeleteObject 源文件，返回迁移结果

### Requirement: Mistake 服务新增预签名 URL 接口

Mistake 服务 SHALL 提供 `GetPresignedImageUrl` gRPC 接口，为 `mistakes/` 路径下的图片生成预签名 URL。

#### Scenario: 生成错题图片预签名 URL
- **WHEN** BFF 调用 `GetPresignedImageUrl` 传入 object_path、expiry_seconds
- **THEN** Mistake 服务生成预签名 URL 并返回

### Requirement: Mistake 审核迁移改为调用 Student gRPC

Mistake 服务审核通过时 SHALL 调用 Student gRPC `MigrateToMistake` 迁移图片，禁止直接操作 OSS。

#### Scenario: 错题审核通过迁移图片
- **WHEN** `ReviewMistakeItem` 或 `CompleteUploadReview` 审核通过
- **THEN** Mistake 调用 Student gRPC `MigrateToMistake`，不再直接 `CopyObject/DeleteObject`

### Requirement: User Portal 去除 IOssService 依赖

User Portal SHALL 移除 `IOssService` 依赖，图片操作全部通过 gRPC 代理。

#### Scenario: 图片暂存上传
- **WHEN** 前端上传图片到 User Portal
- **THEN** User Portal 调用 Student gRPC `UploadStagingImage`，不再直接操作 OSS

#### Scenario: 图片读取
- **WHEN** 前端请求图片
- **THEN** User Portal 根据路径前缀调用 Student 或 Mistake gRPC `GetPresignedImageUrl`，返回 302 Redirect

### Requirement: Teacher Portal 去除 IOssService 依赖

Teacher Portal SHALL 移除 `IOssService` 和 `ThumbnailService` 依赖，图片读取通过 gRPC 代理。

#### Scenario: 图片读取
- **WHEN** 前端请求图片
- **THEN** Teacher Portal 根据路径前缀调用 Student 或 Mistake gRPC `GetPresignedImageUrl`，返回 302 Redirect

### Requirement: Admin Portal 业务逻辑自治

Admin Portal SHALL 自行实现 Admin 特有的业务逻辑，不再依赖其他服务的 Admin 专用接口。

#### Scenario: OSS 审计浏览
- **WHEN** Admin Portal 执行 OSS 审计
- **THEN** 直接调用 `IOssService.ListObjectsAsync` 浏览 OSS，调用通用 gRPC 聚合 Student/Mistake 的引用路径

#### Scenario: 僵尸文件清理
- **WHEN** Admin Portal 清理僵尸文件
- **THEN** 直接调用 `IOssService.DeleteAsync` 删除 OSS 文件，调用通用 gRPC 清理指纹数据

#### Scenario: 图片迁移
- **WHEN** Admin Portal 执行图片迁移
- **THEN** 调用 Student gRPC `MigrateToMistake`

### Requirement: Student 服务移除 Admin 专用 gRPC 接口

Student 服务 SHALL 移除 `StudentManagementGrpcService` 整体（10 个 Admin 专用接口）。

#### Scenario: Admin Portal 管理上传记录
- **WHEN** Admin Portal 需要管理上传记录
- **THEN** 调用 Student 通用 gRPC 接口（需确保通用接口支持管理端身份调用）

### Requirement: Mistake 服务移除 Admin 专用 gRPC 接口

Mistake 服务 SHALL 移除 `GetAllReferencedImagePaths` 接口。

#### Scenario: Admin Portal 获取错题引用路径
- **WHEN** Admin Portal 需要获取 Mistake 中所有被引用的图片路径
- **THEN** 调用 Mistake 通用 gRPC 分页遍历错题条目，在 Admin Portal 后端自行聚合路径

### Requirement: 缩略图由后端服务生成

Student/Mistake 服务 SHALL 在 `GetPresignedImageUrl` 中支持 `size` 参数，首次请求时生成缩略图并缓存到 OSS `thumbnails/` 路径，后续请求直接返回缓存的预签名 URL。

#### Scenario: 首次请求缩略图
- **WHEN** BFF 调用 `GetPresignedImageUrl` 传入 size=thumbnail
- **THEN** 后端服务生成缩略图，上传到 `thumbnails/{hash}_thumbnail.jpg`，返回预签名 URL

#### Scenario: 后续请求缩略图
- **WHEN** BFF 再次调用 `GetPresignedImageUrl` 传入 size=thumbnail
- **THEN** 后端服务检查 `thumbnails/` 下是否已有缓存，有则直接返回预签名 URL

## MODIFIED Requirements

### Requirement: OSS 凭证分布

改造前 7 个服务持有 OSS 凭证 → 改造后 4 个服务持有（Student、QuestionBank、DocRetrieval、Admin Portal），3 个 BFF 层（User/Teacher/User Portal）完全去除。

> **架构偏差**：Mistake 服务当前仍持有 IOssService（用于 `GetPresignedUrl` 的 ObjectExists、GetPresignedUrl、Download、Upload 缩略图操作）。按 spec 目标，Mistake 不应持有 OSS 凭证，`GetPresignedUrl` 应改为调用 Student gRPC `GetPresignedUrl`。此偏差已记录为遗留项 Task R.1。

### Requirement: 跨服务操作规则

- Mistake 需要迁移图片时，必须通过 Student gRPC `MigrateToMistake`，禁止直接操作 `uploads/`
- BFF 层需要读取图片时，必须通过后端服务的 `GetPresignedImageUrl`，禁止直接访问 OSS
- Admin Portal 审计浏览可直接读 OSS，但删除/移动操作需配合通用 gRPC 清理关联数据

## REMOVED Requirements

### Requirement: StudentManagementGrpcService
**Reason**: 10 个接口全部是 Admin 专用逻辑，违反 Admin 业务逻辑自治原则
**Migration**: Admin Portal 后端通过通用 gRPC + 直接 OSS 操作替代

### Requirement: MistakeGrpcService.GetAllReferencedImagePaths
**Reason**: 唯一调用者是 Admin Portal 审计，是 Admin 特有需求
**Migration**: Admin Portal 后端调用 Mistake 通用 gRPC 分页遍历后自行聚合

### Requirement: BFF 层直接操作 OSS
**Reason**: User/Teacher Portal 不应持有 OSS 凭证，违反 BFF 职责边界
**Migration**: 通过后端服务 gRPC 代理所有 OSS 操作
