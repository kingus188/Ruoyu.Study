# 图片上传（ImageUpload）

## 目的与范围

学生在 User Portal 上传错题图片：先逐张暂存，再一次性提交为一条上传记录，并可按哈希预检重复图片。端点由共享库 `Ruoyu.Study.MistakeUploadBff.Shared` 提供，端点清单、DTO 和三段上传协议见 [MistakeUploadBff.Shared](../../../../ruoyu.common/docs/bff-shared/MistakeUploadBff.md)；请求与响应示例见 [User Portal API — 图片相关 API](../../api.md#图片相关-api)。本文只记录 User Portal 视角的行为与取舍。

不在本能力范围内：图片内容分析（由 Student 的识别流程处理）、图片格式校验（只检查文件非空和大小）、上传进度通知、上传记录的后续管理（见 [上传记录管理](../UploadRecord/UploadRecordManagement.md)）。

## 当前契约

| 端点 | 当前行为 |
|---|---|
| `POST /api/image/upload-part` | multipart 表单取第一个文件；不绑定学生。请求体上限 20MB，单张上限 15MB。成功返回 `{ partId, ossPath, size }` |
| `POST /api/image/upload` | 请求体 `studentId`、`partIds`；把每个 `partId` 组装为 `uploads/staging/{partId}/upload.jpg` 后提交给 Student，返回 `success`、`uploadRecordId`、`imageCount` 和 `duplicates` |
| `POST /api/image/check-images` | 请求体 `studentId`、`imageHashes`；返回每张图片是否已存在及所属上传记录 |

学生归属：`upload` 与 `check-images` 只接受当前账户可访问的学生，并只把服务端规范学生 ID 转发给 Student；缺少学生、学生不属于当前账户或查询与请求体学生不一致时返回 403 `STUDENT_FORBIDDEN`，不调用 Student。完整规则见 [学生归属校验](../../api.md#学生归属校验)。`upload-part` 不绑定学生，不做归属校验。

错误与失败：

| 场景 | 结果 |
|---|---|
| `upload-part` 表单读取失败 | 400 "图片数据读取失败" |
| `upload-part` 缺少文件或文件为空 | 400 "缺少图片文件" |
| `upload-part` 单张超过 15MB | 400 "单张图片不能超过15MB" |
| `upload-part` Student 暂存返回失败 | 400，消息为 Student 返回的错误信息 |
| `upload-part` 暂存过程抛出异常 | 400 "图片保存失败，请重试" |
| `upload` 的 `partIds` 为空 | 400 "请至少上传一张图片" |
| `upload` 的 `partId` 含非字母数字字符 | 400 "无效的上传片段标识"（防止路径注入） |
| `upload` 调用 Student 抛出异常 | 502 "图片上传服务暂不可用"；BFF 不清理已暂存文件，暂存文件的生命周期由 Student 负责 |
| `check-images` 的 `imageHashes` 为空 | 400 "缺少图片哈希" |
| `check-images` 调用 Student 抛出异常 | 502，无响应体 |

## Reupload selection

The failed-record reupload dialog accepts up to nine nonempty images in one
selection, with the existing 15 MiB per-image limit. Each file is staged through
`upload-part` in selection order, then all returned part IDs are committed in
one `upload` request. A staging failure never commits a partial batch. While
uploading, duplicate submissions are blocked and the dialog shows its uploading
state. A student change prevents remaining staging and final commit for the old
selection. The existing Student staging cleanup lifecycle also owns uncommitted
parts; the frontend does not retry or delete them automatically.

The regression coverage executes the actual record-list component in
`tests/frontend/pending-returned-records.test.cjs`, including ordered multi-file
commit, staging failure, count validation, duplicate submission and student
switching.

## 实现与依赖

- 控制器：`src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/ImageUploadController.cs`；User Portal 通过 `ProjectReference` 加载，在 `src/user_portal/backend/WebApi/Program.cs` 注册所需的 Student HTTP Client、`AddMemoryCache` 和 `FormOptions`。
- 归属校验：User Portal 的 `src/user_portal/backend/WebApi/Services/StudentOwnershipFilter.cs`（在 `Program.cs` 的 `AddControllers` 中注册），基于 `StudentAuthorizationService.ValidateAsync`。
- 下游：`IStudentHttpClient` 的 `StageImageAsync`、`UploadImagesByPathsAsync`、`CheckImagesExistAsync`。BFF 不持有对象存储凭证，暂存和转正都由 Student 完成。
- 哈希透传：`upload-part` 已把图片字节读入内存，顺带计算 SHA-256（小写 hex），暂存成功后以 `stagingPath` 为键写入进程内 `IMemoryCache`，有效期 1 小时。`upload` 和 `append-images` 只有在本批全部 `stagingPath` 都命中缓存时才把哈希列表作为 `client_hashes` 传给 Student，否则不传，由 Student 自行下载暂存文件计算哈希，去重语义不变。哈希不返回前端、不写日志、不落盘；BFF 重启、缓存过期或请求落到其他实例都只会走兜底路径。

## 验证

- 共享库控制器行为：`src/ruoyu.common/test/Ruoyu.Study.MistakeUploadBff.Shared.Tests/ImageUploadControllerTests.cs`。
- User Portal 归属校验（他人学生、规范 ID 转发、学生信息失败、缺少学生、查询与请求体不一致、取消透传、`upload-part` 与匿名 `GET /api/image` 不受影响）：`src/user_portal/backend/Tests/StudentOwnershipFilterTests.cs`。
- 当前没有专门覆盖 `client_hashes` 透传的 BFF 测试。

```bash
dotnet test src/ruoyu.common/test/Ruoyu.Study.MistakeUploadBff.Shared.Tests/Ruoyu.Study.MistakeUploadBff.Shared.Tests.csproj --configuration Release
dotnet test src/user_portal/backend/UserPortal.sln --configuration Release
```
