# MistakeUploadBff.Shared — 错题上传共享库

路径：`src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/`

引用方：user_portal、teacher_portal、assistant_portal

提供图片上传、上传记录管理、学生待处理列表等 12 个端点。

## 端点清单（11 个）

### ImageUploadController（4 个）

路径：`src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/ImageUploadController.cs`

| 方法 | 路径 | 用途 | 实现位置（行号） |
|------|------|------|-----------------|
| POST | `/api/image/upload-part` | 上传单张图片（分片） | `ImageUploadController.cs:44` |
| POST | `/api/image/upload` | 提交上传（组装 + 去重） | `ImageUploadController.cs:103` |
| POST | `/api/image/check-images` | 图片去重预检（SHA-256） | `ImageUploadController.cs:197` |
| GET | `/api/image` | 图片预签名 URL 代理（按 objectPath 分流到 Mistake HTTP/Student HTTP） | `ImageUploadController.cs:236` |

### UploadRecordController（8 个）

路径：`src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/UploadRecordController.cs`

| 方法 | 路径 | 用途 | 实现位置（行号） |
|------|------|------|-----------------|
| GET | `/api/pending/list` | 学生待处理列表 | `UploadRecordController.cs:34` |
| POST | `/api/pending/batch-status` | 批量状态查询（清理僵尸条目） | `UploadRecordController.cs:129` |
| GET | `/api/upload-record/list` | 上传记录分页 | `UploadRecordController.cs:179` |
| GET | `/api/upload-record/{id}` | 上传记录详情 | `UploadRecordController.cs:314` |
| DELETE | `/api/upload-record/{id}/image/{imageIndex}` | 删除记录中的单张图 | `UploadRecordController.cs:391` |
| DELETE | `/api/upload-record/{id}` | 删除上传记录 | `UploadRecordController.cs:430` |
| POST | `/api/upload-record/{id}/append-images` | 追加图片 | `UploadRecordController.cs:484` |
| POST | `/api/upload-record/{id}/resubmit` | 重新提交（Returned → Pending） | `UploadRecordController.cs:590` |

> 注：`GET /api/image` 端点（图片预签名 URL 代理）已收敛到共享库 `ImageUploadController.GetImage`（见下表第 4 行），由 `objectPath.StartsWith("mistakes/", ...)` 分流到 Mistake HTTP Client（`IMistakeHttpClient`）或 Student HTTP Client（`IStudentHttpClient`）的 `GetPresignedUrl`。teacher_portal / Ruoyu.Admin 不再各自维护本地 ImageController。

| 方法 | 路径 | 用途 | 实现位置（行号） |
|------|------|------|-----------------|
| GET | `/api/image` | 图片预签名 URL 代理（按 objectPath 分流到 Mistake HTTP/Student HTTP） | `ImageUploadController.cs:236` |

## 三段上传协议

1. **分片上传**：客户端对每张图片调用 `POST /api/image/upload-part`（multipart form `image`），获得 `partId` + `ossPath`
2. **去重预检**（可选）：客户端计算 SHA-256，调 `POST /api/image/check-images` 与服务端已存在记录对比
3. **批量提交**：客户端收集所有 `partId`，调 `POST /api/image/upload` 组装为上传记录

支持断点续传和去重。每张图片一个 part（非真正的分片续传）。

## SHA-256 去重

- 客户端计算 hash → 调 `check-images` 与服务端对比
- 同批次内重复（前端检测）+ 服务端已存在记录（后端检测）

## 僵尸条目清理

`GET /api/pending/list` 返回的列表可能含已处理项。客户端应调用 `POST /api/pending/batch-status` 静默清理。

## 上传记录管理（returned 状态三按钮）

学生端 user_portal 在 returned 状态下提供三个操作：
1. **删除此记录** — `DELETE /api/upload-record/{id}`
2. **再次提交** — `POST /api/upload-record/{id}/resubmit`（Returned → Pending）
3. **追加图片** — `POST /api/upload-record/{id}/append-images`（先 upload-part 拿 partId）

各 Portal 接入这些端点时应完整支持三个操作。

## studentId 参数要求

所有上传记录管理端点均要求 `studentId` 查询参数：
- user_portal：从 `selectedStudent.value?.id` 获取（学生选择器，学生本人）
- assistant_portal：从 `targetStudentId.value` 获取（手动输入的目标学生 ID）

## DTO 定义

路径：`src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/Models/MistakeUploadModels.cs`

主要类型：
- `ImageUploadResponse` / `ImageUploadCommitRequest`
- `CheckImagesRequest` / `CheckImagesResponse` / `ImageExistenceResultItem` / `DuplicateImageInfoItem`
- `AppendImagesRequest` / `AppendImagesResponse`
- `UploadRecordListResponse` / `UploadRecordItem` / `UploadRecordDetailResponse`
- `UploadRecordDeleteResponse` / `UploadRecordResubmitResponse`
- `PendingListResponse` / `PendingItem` / `BatchStatusRequest`

## 依赖

- `Ruoyu.Study.MistakeBff.HttpClients`（Mistake HTTP Client `IMistakeHttpClient` + Student HTTP Client `IStudentHttpClient`）
- `Ruoyu.Study.Common`（共享常量、OSS 服务）
- ASP.NET Core（Controller 基础设施、MemoryCache、FormOptions）

## Mistake 图片代理的失败与取消

三个 Portal 都注册共享 `ImageUploadController.GetImage`。`mistakes/` 分支使用[共享 Mistake 失败/取消边界](./MistakeBff.HttpClients.md)：合法 presigned URL 保持 302，合法空 URL 保持 404；应用 400/409 返回对应状态码和固定提示，认证拒绝、未知状态、合同错误、传输失败或非调用方 timeout 返回安全 502。未知失败立即停止，不向 Student 或其他来源 fallback，也不记录远端 body、message、异常、URI 或活 signed URL。

调用方 CancellationToken / RequestAborted 预取消、发送中/读取中取消透传并停止后续 I/O；取消不承诺服务端回滚。Student 图片分支保留其原有成功、失败与存储合同。User/Teacher/Assistant 实际 Program 的 DI/HTTP 测试均覆盖 Mistake 图片分支；完整版本回退恢复旧错误报告，不能保留新负向保证。
