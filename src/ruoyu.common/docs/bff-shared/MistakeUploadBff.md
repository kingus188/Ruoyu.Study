# MistakeUploadBff.Shared — 错题上传共享库

[Emenda extraction](EmendaExtraction.md) accepts new worksheet photos. Both portals display historical Student uploads. Homework, check-ins and teacher attachments still use image staging.

路径：`src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/`

引用方：user_portal、teacher_portal

The controllers expose nine endpoints for staging, image access and historical record management.

## Endpoints

### ImageUploadController

路径：`src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/ImageUploadController.cs`

| Method | Path | Purpose |
|------|------|------|
| POST | `/api/image/upload-part` | Stage one image |
| POST | `/api/image/check-images` | Check image fingerprints |
| GET | `/api/image` | Get a signed image URL |

### UploadRecordController

路径：`src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/UploadRecordController.cs`

| Method | Path | Purpose |
|------|------|------|
| GET | `/api/pending/list` | List pending records |
| POST | `/api/pending/batch-status` | Check status in batches |
| GET | `/api/upload-record/list` | Page through historical records |
| GET | `/api/upload-record/{id}` | Read record details |
| DELETE | `/api/upload-record/{id}/image/{imageIndex}` | Delete an image from an existing record |
| DELETE | `/api/upload-record/{id}` | Delete an existing record |

`GET /api/image` selects Student or Mistake by object path and obtains a temporary URL.

## 僵尸条目清理

`GET /api/pending/list` 返回的列表可能含已处理项。客户端应调用 `POST /api/pending/batch-status` 静默清理。

`batch-status` 通过 `GetUploadRecordStrictAsync` 对授权学生与请求的记录 ID 做精确详情读取，不依赖列表深度。按不同 ID 顺序读取（并发数 1），GUID 不同拼写视为同一身份；响应保留每个输入的原始 ID、顺序和重复项。状态 1/2 映射为 `processing`，3 为 `completed`，4 为 `failed`，5 为 `returned`。只有详情实际 HTTP 404 才返回 `exists=false, status=null`；其他读取失败、无效响应或未知状态整批返回安全 502 `{ success: false, message }`，没有部分成功。客户端遇到失败应保留已有列表。

`ids` 为 null 或空数组时成功返回空数组，不访问 Student；含 null、空白或非字符串条目时整批 400，在任何读取前拒绝。调用方取消透传并停止后续读取。各结果反映各自的学生范围内详情读取，不承诺跨记录原子快照或未来仍存在；学生归属与教职权限仍由宿主 Portal 校验。

## Historical upload records

Students can view historical records and delete returned records or individual images. Choosing “整组重新提交” creates an Emenda extraction task. Administrators can reset an existing record, rotate images and assign them to mistakes.

## studentId 参数要求

Image staging and the public image proxy require no student ID. The pending and upload-record routes take `studentId` in the query string. Image preflight takes it in the request body. Each host portal checks ownership.

- **user_portal**：前端传学生选择器中的本人学生（`selectedStudent.value?.id`）。Portal 注册 `StudentOwnershipFilter`（`src/user_portal/backend/WebApi/Services/StudentOwnershipFilter.cs`），对本程序集的 action 默认拒绝：只有上述两个豁免 action 不需要学生；其余 action 必须携带当前账户可访问的 `studentId`（经 `StudentAuthorizationService.ValidateAsync` 校验），并在 action 执行前把查询参数和请求体中的值替换为服务端规范 ID 后再转发。缺少 `studentId`、学生不属于当前账户、查询与请求体的学生不一致、重复的 `studentId` 查询参数、学生信息服务失败或令牌缺少账户 ID 时，返回 HTTP 403 `{ "success": false, "errorCode": "STUDENT_FORBIDDEN", "message": "无权访问该学生的数据" }`，且不调用 Student；调用方取消请求时取消直接透传，不替换为 403/502。在 user_portal 中缺少 `studentId` 不再返回各 action 原有的 400。共享库将来新增的 action 在 user_portal 中同样默认拒绝，直到明确决定其归属规则。
- **teacher_portal**：除匿名 `GET /api/image` 外，本库全部 action（包括 `upload-part`）只对本 Portal 登记的教职人员开放：Portal 注册共享 `StaffPortalAuthorizationFilter`，按 `IRoleStore` 在每次请求时确认教师身份；其他已认证令牌（学生、另一 Portal 的教职人员、已被移除的教职人员）返回 403 `STAFF_FORBIDDEN`，校验不可用时返回 503 `STAFF_CHECK_UNAVAILABLE`，均不调用 Student，规则见 [教职 Portal 的共享错题端点授权](../authentication.md#教职-portal-的共享错题端点授权)。通过校验的教职人员原样透传请求中的 `studentId`，可代任意学生操作（现行产品规则；前端取共享 `useStudentContext().currentStudentId`）。

Student 对每个上传记录操作都按 (recordId, studentId) 定位记录，因此 user_portal 只转发已校验的学生 ID 后，把自己的学生 ID 与他人记录 ID 配对也无法访问他人记录。

## DTO 定义

路径：`src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/Models/MistakeUploadModels.cs`

主要类型：
- `CheckImagesRequest` / `CheckImagesResponse` / `ImageExistenceResultItem`
- `UploadRecordListResponse` / `UploadRecordItem` / `UploadRecordDetailResponse`
- `UploadRecordDeleteResponse`
- `PendingListResponse` / `PendingItem` / `BatchStatusRequest`

## 依赖

- `Ruoyu.Study.MistakeBff.HttpClients`（Mistake HTTP Client `IMistakeHttpClient` + Student HTTP Client `IStudentHttpClient`）
- `Ruoyu.Study.Common`（共享常量、OSS 服务）
- ASP.NET Core controllers and FormOptions

## Mistake 图片代理的失败与取消

两个 Portal 都注册共享 `ImageUploadController.GetImage`。`mistakes/` 分支使用[共享 Mistake 失败/取消边界](./MistakeBff.HttpClients.md)：合法 presigned URL 保持 302，合法空 URL 保持 404；应用 400/409 返回对应状态码和固定提示，认证拒绝、未知状态、合同错误、传输失败或非调用方 timeout 返回安全 502。未知失败立即停止，不向 Student 或其他来源 fallback，也不记录远端 body、message、异常、URI 或活 signed URL。

调用方 CancellationToken / RequestAborted 预取消、发送中/读取中取消透传并停止后续 I/O；取消不承诺服务端回滚。Student 图片分支保留其原有成功、失败与存储合同。User/Teacher 实际 Program 的 DI/HTTP 测试均覆盖 Mistake 图片分支；完整版本回退恢复旧错误报告，不能保留新负向保证。
