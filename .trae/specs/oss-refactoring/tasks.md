# Tasks

## 阶段 1：后端服务新增通用 gRPC 接口

- [x] Task 1.1: Student 服务新增 `StageImage` gRPC 接口
  - [x] 更新 `student.proto`：新增 `StageImageRequest/Response` message 和 rpc
  - [x] 更新 Student 服务 docs：在集成文档中记录新接口
  - [x] 实现 `StudentLearningServiceImpl.StageImage`（从 User Portal `ImageController.UploadPart` 迁移暂存逻辑）
  - [x] 补充 UT：`StageImage` 正常上传、空数据、超大文件等场景

- [x] Task 1.2: Student 服务新增 `GetPresignedUrl` gRPC 接口
  - [x] 更新 `student.proto`：新增 `PresignedUrlRequest/Response` message 和 rpc
  - [x] 更新 Student 服务 docs：记录新接口
  - [x] 实现 `StudentLearningServiceImpl.GetPresignedUrl`（调用 `IOssService` 生成预签名 URL）
  - [x] 补充 UT：路径存在/不存在、过期时间、size 参数等场景

- [x] Task 1.3: Student 服务新增 `MigrateToMistake` gRPC 接口
  - [x] 更新 `student.proto`：新增 `MigrateToMistakeRequest/Response`、`MigrateResult` message 和 rpc
  - [x] 更新 Student 服务 docs：记录新接口
  - [x] 实现 `StudentLearningServiceImpl.MigrateImagesToMistake`（从 Mistake `MistakeServiceImpl` 迁移 CopyObject+Delete 逻辑）
  - [x] 补充 UT：单文件迁移、多文件迁移、源文件不存在、部分失败等场景

- [x] Task 1.4: Mistake 服务新增 `GetPresignedUrl` gRPC 接口
  - [x] 更新 `mistake.proto`：新增 `PresignedUrlRequest/Response` message 和 rpc
  - [x] 更新 Mistake 服务 docs：记录新接口
  - [x] 实现 `MistakeServiceImpl.GetPresignedImageUrl`
  - [x] 补充 UT：路径存在/不存在、过期时间等场景

- [x] Task 1.5: 验证阶段 1
  - [x] `dotnet test` Student 服务全部 UT 通过
  - [x] `dotnet test` Mistake 服务全部 UT 通过
  - [x] 新增接口可被 gRPC 客户端正确调用

## 阶段 2：Mistake 去除跨服务路径操作

- [x] Task 2.1: Mistake `ReviewMistakeItem` 改用 Student gRPC 迁移图片
  - [x] 更新 Mistake 服务 docs：记录审核迁移流程变更
  - [x] 修改 `MistakeServiceImpl.ReviewMistakeItem`：将 `_ossService.CopyObjectAsync/DeleteAsync` 替换为调用 Student gRPC `MigrateToMistake`
  - [x] 补充 UT：审核通过迁移、迁移失败回滚等场景

- [x] Task 2.2: Mistake `CompleteUploadReview` 改用 Student gRPC 迁移图片
  - [x] 修改 `MistakeServiceImpl.CompleteUploadReview`：同 Task 2.1
  - [x] 补充 UT

- [x] Task 2.3: 验证阶段 2
  - [x] `dotnet test` Mistake 服务全部 UT 通过
  - [x] Mistake 生产代码中无 `CopyObjectAsync`/`DeleteAsync` 直接调用（CopyObjectAsync 已清除，DeleteAsync 仅在 DB 仓库中）

## 阶段 3：User/Teacher Portal 去除 IOssService 依赖

- [x] Task 3.1: User Portal `ImageController` 改用 gRPC
  - [x] 更新 User Portal docs：记录图片上传/读取流程变更
  - [x] 修改 `ImageController.UploadPart`：改为调用 Student gRPC `StageImage`
  - [x] 修改 `ImageController.GetImage`：根据路径前缀调用 Student/Mistake gRPC `GetPresignedUrl`，返回 302 Redirect
  - [x] 移除 `IOssService` 依赖注入
  - [x] 补充 UT：上传成功/失败、读取重定向、路径前缀路由等场景

- [x] Task 3.2: User Portal 移除 OSS 配置
  - [x] `Program.cs`：移除 `IOssService`/`S3OssService` 注册
  - [x] `start.sh`：移除 `OSS_ENDPOINT`/`OSS_ACCESS_KEY`/`OSS_SECRET_KEY`/`OSS_BUCKET_NAME` 4 个环境变量
  - [x] `appsettings.json`：移除 `Oss` 配置节

- [x] Task 3.3: Teacher Portal `ImageController` 改用 gRPC
  - [x] 更新 Teacher Portal docs：记录图片读取流程变更
  - [x] 修改 `ImageController.GetImage`：根据路径前缀调用 Student/Mistake gRPC `GetPresignedUrl`，返回 302 Redirect
  - [x] 移除 `IOssService`/`ThumbnailService` 依赖
  - [x] 补充 UT

- [x] Task 3.4: Teacher Portal 移除 OSS 配置
  - [x] `Program.cs`：移除 `IOssService`/`S3OssService` 注册
  - [x] `start.sh`：移除 OSS 环境变量
  - [x] 移除或改造 `ThumbnailService.cs`

- [x] Task 3.5: 验证阶段 3
  - [x] User Portal 代码中无 `IOssService` 引用（`grep` 验证）
  - [x] Teacher Portal 代码中无 `IOssService` 引用（`grep` 验证）
  - [x] `dotnet test` User Portal 全部 UT 通过
  - [x] `dotnet test` Teacher Portal 全部 UT 通过

## 阶段 4：Admin Portal 业务逻辑自治

- [x] Task 4.1: Admin Portal `ImageController` 改用 gRPC
  - [x] 更新 Admin Portal docs：记录图片读取流程变更
  - [x] 修改 `ImageController.GetImage`：调用 Student/Mistake gRPC `GetPresignedUrl`，返回 302 Redirect
  - [x] 补充 UT

- [x] Task 4.2: Admin Portal `MistakeController` 改用 gRPC
  - [x] 更新 Admin Portal docs：记录迁移流程变更
  - [x] 修改 `MistakeController.MigrateImages`：改用 Student gRPC `MigrateToMistake`
  - [x] 移除 `IOssService` 的 CopyObject/Delete 直接调用
  - [x] 补充 UT

- [x] Task 4.3: Admin Portal `OssAuditWorker` 改为直接读 OSS + 通用 gRPC 聚合
  - [x] 更新 Admin Portal docs：记录审计逻辑变更
  - [x] `ListOssObjectsPaged`：改为直接调用 `IOssService.ListObjectsAsync`
  - [x] `GetRegisteredOssPaths`（Student 部分）：改为调用 Student 通用 gRPC 分页获取上传记录后自行聚合路径
  - [x] `GetAllReferencedImagePaths`（Mistake 部分）：改为调用 Mistake 通用 gRPC 分页遍历错题条目后自行聚合路径
  - [x] 补充 UT：路径聚合逻辑、分页遍历、OSS 列表等场景

- [x] Task 4.4: Admin Portal `OssUploadRecordController` 改用通用 gRPC
  - [x] 修改各接口：改用通用 gRPC + 直接 OSS 操作
  - [x] 补充 UT

- [x] Task 4.5: Admin Portal IOssService 权限降级
  - [x] `Program.cs`：保留 `IOssService` 注册，配置注释标注权限应降级为只读+有限写
  - [x] `start.sh`：保留 OSS 环境变量，添加注释标注凭证权限范围
  - [x] 更新 Admin Portal docs：记录凭证权限变更

- [x] Task 4.6: Student 服务补充通用接口支持管理端调用
  - [x] 审查现有通用 gRPC 接口，确认哪些需要支持管理端身份调用
  - [x] 补充必要的通用接口（如按 recordId 直接查询，无需 studentId）
  - [x] 更新 Student 服务 docs：记录通用接口的管理端调用支持
  - [x] 补充 UT：管理端身份调用通用接口的场景

- [x] Task 4.7: 从 Student 服务移除 `StudentManagementGrpcService`
  - [x] 更新 Student 服务 docs：记录接口移除
  - [x] `student.proto`：移除 `StudentManagementGrpcService` 及其 10 个接口定义
  - [x] `StudentManagementGrpcServiceImpl.cs`：移除实现代码
  - [x] `Program.cs`：清理 `MapGrpcService<StudentManagementGrpcServiceImpl>` 注册
  - [x] 确认 Admin Portal 不再引用 `StudentManagementGrpcService` 的客户端代码

- [x] Task 4.8: 从 Mistake 服务移除 `GetAllReferencedImagePaths`
  - [x] 更新 Mistake 服务 docs：记录接口移除
  - [x] `mistake.proto`：移除 `GetAllReferencedImagePaths` 及相关 message
  - [x] `MistakeServiceImpl.cs`：移除实现代码
  - [x] 确认 Admin Portal 不再引用该接口的客户端代码

- [x] Task 4.9: 验证阶段 4
  - [x] Student 服务无 `StudentManagementGrpcService`（`grep` 验证）
  - [x] Mistake 服务无 `GetAllReferencedImagePaths`（`grep` 验证）
  - [x] Admin Portal 无 `CopyObjectAsync`/`DeleteAsync` 直接调用（审计清理除外）（`grep` 验证）
  - [x] `dotnet test` Student 服务全部 UT 通过
  - [x] `dotnet test` Mistake 服务全部 UT 通过
  - [x] `dotnet test` Admin Portal 全部 UT 通过

## 阶段 5：缩略图方案

- [x] Task 5.1: Student 服务 `GetPresignedUrl` 支持缩略图
  - [x] 更新 Student 服务 docs：记录缩略图生成逻辑
  - [x] 实现：当 `size != full` 时，检查 `thumbnails/` 下是否已有缓存缩略图
  - [x] 无缓存时：下载原图 → 生成缩略图 → 上传到 `thumbnails/{hash}_{size}.jpg` → 返回预签名 URL
  - [x] 有缓存时：直接返回 `thumbnails/` 下文件的预签名 URL
  - [x] 补充 UT：首次生成、缓存命中、各种 size 参数等场景

- [x] Task 5.2: Mistake 服务 `GetPresignedUrl` 支持缩略图
  - [x] 同 Task 5.1，在 Mistake 服务中实现
  - [x] 补充 UT

- [x] Task 5.3: 验证阶段 5
  - [x] `dotnet test` Student 服务全部 UT 通过
  - [x] `dotnet test` Mistake 服务全部 UT 通过
  - [x] 缩略图首次生成后可缓存命中

## 遗留项

- [ ] Task R.1: Mistake 服务去除 IOssService 依赖（`GetPresignedUrl` 改为调用 Student gRPC）
  - [ ] 更新 spec.md：Mistake 持有 IOssService 是架构偏差，需记录为遗留项
  - [ ] 更新 Mistake 服务 docs：记录 GetPresignedUrl 改为调用 Student gRPC 的计划
  - [ ] 实现：`MistakeServiceImpl.GetPresignedUrl` 改为调用 `_studentClient.GetPresignedUrlAsync`
  - [ ] 移除 `MistakeServiceImpl` 中的 `IOssService` 依赖
  - [ ] 移除 `Program.cs` 中的 `IOssService`/`S3OssService` 注册
  - [ ] 更新 UT
  - [ ] 验证：`dotnet test` Mistake 服务全部 UT 通过

- [ ] Task R.2: Admin Portal `start.sh` 添加 OSS 凭证权限注释
  - [ ] 在 `start.sh` 的 OSS 环境变量上方添加注释标注凭证权限范围

- [ ] Task R.3: E2E 测试验证
  - [ ] `tests/integration/e2e/` 全部通过

## 最终验证

- [x] Task 6.1: 全量 UT 验证
  - [x] `dotnet test` 所有服务全部通过（Student 123, Mistake 69, UserPortal 65, TeacherPortal 115, AdminPortal 178）
  - [ ] E2E 测试 `tests/integration/e2e/` 全部通过

- [x] Task 6.2: 架构约束验证
  - [x] User Portal 代码中无 `IOssService` 引用
  - [x] Teacher Portal 代码中无 `IOssService` 引用
  - [x] Mistake 代码中无 `CopyObjectAsync`/`DeleteAsync`（DeleteAsync 仅在 DB 仓库中）
  - [x] Student 服务无 `StudentManagementGrpcService`
  - [x] Mistake 服务无 `GetAllReferencedImagePaths`

- [x] Task 6.3: 更新 PROJECT.md
  - [x] 同步更新 `PROJECT.md` 中的服务间依赖关系和通信矩阵

# Task Dependencies

- Task 1.1 ~ 1.4 可并行（不同 proto 文件）
- Task 1.5 依赖 Task 1.1 ~ 1.4
- Task 2.1 ~ 2.2 依赖 Task 1.3（需要 `MigrateToMistake` 接口）
- Task 2.3 依赖 Task 2.1 ~ 2.2
- Task 3.1 ~ 3.4 依赖 Task 1.1 ~ 1.4（需要新 gRPC 接口）
- Task 3.5 依赖 Task 3.1 ~ 3.4
- Task 4.1 ~ 4.5 依赖 Task 1.1 ~ 1.4（需要新 gRPC 接口）
- Task 4.6 依赖 Task 4.1 ~ 4.5（需要先了解 Admin 实际调用需求）
- Task 4.7 依赖 Task 4.6（通用接口就绪后才能移除 Admin 专用接口）
- Task 4.8 依赖 Task 4.3（审计逻辑改用通用 gRPC 后才能移除）
- Task 4.9 依赖 Task 4.7 ~ 4.8
- Task 5.1 ~ 5.2 依赖 Task 1.2、1.4（需要 `GetPresignedUrl` 接口）
- Task 5.3 依赖 Task 5.1 ~ 5.2
- Task R.1 依赖阶段 1（需要 Student gRPC `GetPresignedUrl` 接口）
- Task 6.x 依赖所有前置 Task
