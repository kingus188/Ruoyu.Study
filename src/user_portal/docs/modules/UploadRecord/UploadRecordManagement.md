# 上传记录管理（UploadRecordManagement）

## 目的与范围

The student Portal lists historical Student upload records and supports deletion of returned records or individual images. Replacing failed or returned photos starts a [new worksheet extraction](../Image/ImageUpload.md). Student records keep their original IDs and processing status. On phones their detail leads with upload time, image count, status and available actions before the original photos.

## 当前契约

These routes use the signed-in student’s authorized `studentId` query parameter.

学生归属：只接受当前账户可访问的学生，并只把服务端规范学生 ID 转发给 Student；缺少学生、学生不属于当前账户、学生信息服务失败或查询与请求体学生不一致时返回 403 `STUDENT_FORBIDDEN`，不调用 Student。完整规则见 [学生归属校验](../../api.md#学生归属校验)。Student 对每个记录操作都按（记录 ID，学生 ID）定位记录，因此用自己的学生 ID 配合他人记录 ID 也无法访问他人记录。

状态显示：Student 上传状态 1（Pending）和 2（Processing）都显示为 `processing`，3 为 `completed`，4 为 `failed`，5 为 `returned`。

| 端点 | 当前行为 |
|---|---|
| `GET /api/pending/list` | 支持 `page`（默认 1，小于 1 时按 1 处理）、`pageSize`（默认 10，最大 50）；按页向 Student 查询全部状态的记录，并对返回的这一页按 returned → failed → Pending → Processing → 其他排序，同组按创建时间倒序；每条含缩略图与图片 URL、`comments`、`returnReason` |
| `POST /api/pending/batch-status` | 请求体 `{ ids: [...] }`；`ids` 为空或 null 时成功返回空数组且不读取 Student。按当前学生与请求的记录 ID 逐项精确查询，不受列表分页深度影响；相同 ID（含 GUID 大小写等不同拼写）只读取一次，响应保留原始 ID、顺序和重复项。每项返回 `id`、`exists`、`status`；只有 Student 详情实际返回 404 时为 `exists=false, status=null`。含 null、空白或非字符串条目时整批 400，且不读取 Student；其他下游失败、响应不完整或未知状态时整批 502，不返回部分结果。前端仅在成功时静默清理列表，失败时保留原列表，取消请求时停止后续读取 |
| `GET /api/upload-record/{id}` | 返回记录详情；记录不存在或 Student 返回失败时为 200 `success=false` "记录不存在" |
| `DELETE /api/upload-record/{id}` | 删除记录并要求 Student 同时删除存储文件；Student 返回失败时为 200 `success=false` "记录已锁定，无法删除"，成功为 "删除成功" |
| `DELETE /api/upload-record/{id}/image/{imageIndex}` | 原样返回 Student 的 `success`、`message`、`recordDeleted`、`imageCount`；删除最后一张图片时记录随之删除 |

以上端点调用 Student 抛出异常时返回 502。

## 前端呈现

- Student uploads and Emenda extraction jobs use the same cards in the Processing list. Each accepted photo set adds one card. The Mistakes tab counts failed uploads for the selected student. Failed extraction cards open the task detail, where the student can retry with the original photos or choose replacements. Historical failed records open the complete-set picker from their card or detail. Returned records show the reason in their detail drawer and offer a complete-set submission.
- Returned records retain the existing record and image deletion controls.
- `returned` 记录展示 `returnReason`（教师退回原因），为空时展示 "教师已退回此记录，请重新上传"；不展示 `comments`，避免与错题根因混淆。其他状态不展示 `returnReason`。
- 打开详情时若接口返回 `success=false`，前端提示 "该记录已被处理完成"，并从列表移除该记录。

## 实现与依赖

- 控制器：`src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/UploadRecordController.cs`，状态映射在同库 `Models/MistakeUploadModels.cs` 的 `Mappings`。
- 归属校验：User Portal 的 `src/user_portal/backend/WebApi/Services/StudentOwnershipFilter.cs`。
- 下游：`IStudentHttpClient` 的上传记录方法（查询、删除、删除图片）。
- 前端：`src/user_portal/frontend/src/components/RecordList.vue`、`UploadRecordCard.vue`、`RecordDetail.vue`、`RecordCard.vue`。

## 验证

- 严格 Student 详情查询：`src/ruoyu.common/test/Ruoyu.Study.MistakeBff.HttpClients.Tests/StudentUploadRecordLookupTests.cs`。
- 精确批量查询与失败/取消 HTTP 回归：`src/ruoyu.common/test/Ruoyu.Study.MistakeUploadBff.Shared.Tests/BatchStatusLookupTests.cs`。
- 共享库控制器行为：`src/ruoyu.common/test/Ruoyu.Study.MistakeUploadBff.Shared.Tests/UploadRecordControllerTests.cs`。
- User Portal 归属校验：`src/user_portal/backend/Tests/StudentOwnershipFilterTests.cs`。

```bash
dotnet test src/ruoyu.common/test/Ruoyu.Study.MistakeUploadBff.Shared.Tests/Ruoyu.Study.MistakeUploadBff.Shared.Tests.csproj --configuration Release
dotnet test src/user_portal/backend/UserPortal.sln --configuration Release
```
