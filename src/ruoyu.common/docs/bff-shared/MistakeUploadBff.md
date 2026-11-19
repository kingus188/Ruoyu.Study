# MistakeUploadBff.Shared — 错题上传共享库

The student Portal excludes the legacy upload commit, append-images and resubmit actions from routing. Student mistake photo submissions use [worksheet extraction](EmendaExtraction.md). Homework and daily check-ins retain upload-part staging. The legacy write routes below apply to staff hosts.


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
| POST | `/api/pending/batch-status` | 批量状态查询（清理僵尸条目） | `UploadRecordController.cs:117` |
| GET | `/api/upload-record/list` | 上传记录分页 | `UploadRecordController.cs:159` |
| GET | `/api/upload-record/{id}` | 上传记录详情 | `UploadRecordController.cs:278` |
| DELETE | `/api/upload-record/{id}/image/{imageIndex}` | 删除记录中的单张图 | `UploadRecordController.cs:341` |
| DELETE | `/api/upload-record/{id}` | 删除上传记录 | `UploadRecordController.cs:369` |
| POST | `/api/upload-record/{id}/append-images` | 追加图片 | `UploadRecordController.cs:408` |
| POST | `/api/upload-record/{id}/resubmit` | 重新提交（Returned → Pending） | `UploadRecordController.cs:494` |

> 注：`GET /api/image` 端点（图片预签名 URL 代理）已收敛到共享库 `ImageUploadController.GetImage`（见下表第 4 行），由 `objectPath.StartsWith("mistakes/", ...)` 分流到 Mistake HTTP Client（`IMistakeHttpClient`）或 Student HTTP Client（`IStudentHttpClient`）的 `GetPresignedUrl`。teacher_portal 不再各自维护本地 ImageController。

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

`batch-status` 通过 `GetUploadRecordStrictAsync` 对授权学生与请求的记录 ID 做精确详情读取，不依赖列表深度。按不同 ID 顺序读取（并发数 1），GUID 不同拼写视为同一身份；响应保留每个输入的原始 ID、顺序和重复项。状态 1/2 映射为 `processing`，3 为 `completed`，4 为 `failed`，5 为 `returned`。只有详情实际 HTTP 404 才返回 `exists=false, status=null`；其他读取失败、无效响应或未知状态整批返回安全 502 `{ success: false, message }`，没有部分成功。客户端遇到失败应保留已有列表。

`ids` 为 null 或空数组时成功返回空数组，不访问 Student；含 null、空白或非字符串条目时整批 400，在任何读取前拒绝。调用方取消透传并停止后续读取。各结果反映各自的学生范围内详情读取，不承诺跨记录原子快照或未来仍存在；学生归属与教职权限仍由宿主 Portal 校验。

## 上传记录管理（returned 状态三按钮）

学生端 user_portal 在 returned 状态下提供三个操作：
1. **删除此记录** — `DELETE /api/upload-record/{id}`
2. **再次提交** — `POST /api/upload-record/{id}/resubmit`（Returned → Pending）
3. **追加图片** — `POST /api/upload-record/{id}/append-images`（先 upload-part 拿 partId）

各 Portal 接入这些端点时应完整支持三个操作。

## studentId 参数要求

除 `POST /api/image/upload-part`（暂存，不绑定学生）与匿名 `GET /api/image` 外，其余端点都按请求携带 `studentId`：`/api/pending/*` 与 `/api/upload-record/*` 用查询参数，`/api/image/upload`、`/api/image/check-images`、`/api/upload-record/{id}/append-images` 用请求体字段。共享库本身不校验调用方与 `studentId` 的关系，归属校验由宿主 Portal 负责：

- **user_portal**：前端传学生选择器中的本人学生（`selectedStudent.value?.id`）。Portal 注册 `StudentOwnershipFilter`（`src/user_portal/backend/WebApi/Services/StudentOwnershipFilter.cs`），对本程序集的 action 默认拒绝：只有上述两个豁免 action 不需要学生；其余 action 必须携带当前账户可访问的 `studentId`（经 `StudentAuthorizationService.ValidateAsync` 校验），并在 action 执行前把查询参数和请求体中的值替换为服务端规范 ID 后再转发。缺少 `studentId`、学生不属于当前账户、查询与请求体的学生不一致、重复的 `studentId` 查询参数、学生信息服务失败或令牌缺少账户 ID 时，返回 HTTP 403 `{ "success": false, "errorCode": "STUDENT_FORBIDDEN", "message": "无权访问该学生的数据" }`，且不调用 Student；调用方取消请求时取消直接透传，不替换为 403/502。在 user_portal 中缺少 `studentId` 不再返回各 action 原有的 400。共享库将来新增的 action 在 user_portal 中同样默认拒绝，直到明确决定其归属规则。
- **teacher_portal / assistant_portal**：除匿名 `GET /api/image` 外，本库全部 action（包括 `upload-part`）只对本 Portal 登记的教职人员开放：Portal 注册共享 `StaffPortalAuthorizationFilter`，按 `IRoleStore` 在每次请求时确认教师或助教身份；其他已认证令牌（学生、另一 Portal 的教职人员、已被移除的教职人员）返回 403 `STAFF_FORBIDDEN`，校验不可用时返回 503 `STAFF_CHECK_UNAVAILABLE`，均不调用 Student，规则见 [教职 Portal 的共享错题端点授权](../authentication.md#教职-portal-的共享错题端点授权)。通过校验的教职人员原样透传请求中的 `studentId`，可代任意学生操作（现行产品规则；前端取共享 `useStudentContext().currentStudentId`）。

Student 对每个上传记录操作都按 (recordId, studentId) 定位记录，因此 user_portal 只转发已校验的学生 ID 后，把自己的学生 ID 与他人记录 ID 配对也无法访问他人记录。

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
