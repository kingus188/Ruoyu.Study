# 上传记录管理（UploadRecordManagement）

## 目的与范围

学生在 User Portal 查看自己的上传记录和处理状态，并对教师退回的记录执行删除、删除单张图片、追加图片或再次提交。端点由共享库 `Ruoyu.Study.MistakeUploadBff.Shared` 提供，端点清单、DTO 和 returned 状态三个操作的约定见 [MistakeUploadBff.Shared](../../../../ruoyu.common/docs/bff-shared/MistakeUploadBff.md)；请求与响应示例见 [User Portal API — 上传记录相关 API](../../api.md#上传记录相关-api)。本文只记录 User Portal 视角的行为。

上传记录只是图片容器，不携带学科、年级或分类；这些属性由下游错题携带。不在本能力范围内：创建上传记录（见 [图片上传](../Image/ImageUpload.md)）、Student 内部的状态流转和识别分析。

## 当前契约

所有端点都需要登录，并携带 `studentId`：`append-images` 用请求体字段，其余用查询参数。

学生归属：只接受当前账户可访问的学生，并只把服务端规范学生 ID 转发给 Student；缺少学生、学生不属于当前账户、学生信息服务失败或查询与请求体学生不一致时返回 403 `STUDENT_FORBIDDEN`，不调用 Student。完整规则见 [学生归属校验](../../api.md#学生归属校验)。Student 对每个记录操作都按（记录 ID，学生 ID）定位记录，因此用自己的学生 ID 配合他人记录 ID 也无法访问他人记录。

状态显示：Student 上传状态 1（Pending）和 2（Processing）都显示为 `processing`，3 为 `completed`，4 为 `failed`，5 为 `returned`。

| 端点 | 当前行为 |
|---|---|
| `GET /api/pending/list` | 支持 `page`（默认 1，小于 1 时按 1 处理）、`pageSize`（默认 10，最大 50）；按页向 Student 查询全部状态的记录，并对返回的这一页按 returned → failed → Pending → Processing → 其他排序，同组按创建时间倒序；每条含缩略图与图片 URL、`comments`、`returnReason` |
| `POST /api/pending/batch-status` | 请求体 `{ ids: [...] }`；`ids` 为空或 null 时成功返回空数组且不读取 Student。按当前学生与请求的记录 ID 逐项精确查询，不受列表分页深度影响；相同 ID（含 GUID 大小写等不同拼写）只读取一次，响应保留原始 ID、顺序和重复项。每项返回 `id`、`exists`、`status`；只有 Student 详情实际返回 404 时为 `exists=false, status=null`。含 null、空白或非字符串条目时整批 400，且不读取 Student；其他下游失败、响应不完整或未知状态时整批 502，不返回部分结果。前端仅在成功时静默清理列表，失败时保留原列表，取消请求时停止后续读取 |
| `GET /api/upload-record/list` | `category=pending` 时取学生最近 100 条记录，只保留状态 1、2、4，按创建时间倒序全部返回；否则使用 Student 分页 |
| `GET /api/upload-record/{id}` | 返回记录详情；记录不存在或 Student 返回失败时为 200 `success=false` "记录不存在" |
| `DELETE /api/upload-record/{id}` | 删除记录并要求 Student 同时删除存储文件；Student 返回失败时为 200 `success=false` "记录已锁定，无法删除"，成功为 "删除成功" |
| `DELETE /api/upload-record/{id}/image/{imageIndex}` | 原样返回 Student 的 `success`、`message`、`recordDeleted`、`imageCount`；删除最后一张图片时记录随之删除 |
| `POST /api/upload-record/{id}/append-images` | 请求体 `studentId`、`partIds`；`partIds` 为空返回 400 "请至少上传一张图片"，含非字母数字字符返回 400 "无效的上传片段标识"；返回 `success`、`imageCount`、`duplicates`，失败消息来自 Student。哈希透传规则与 [图片上传](../Image/ImageUpload.md#实现与依赖) 相同 |
| `POST /api/upload-record/{id}/resubmit` | 先读取记录：不存在为 200 `success=false` "记录不存在或无权操作"；状态不是 returned 为 "记录状态不允许再次提交"；否则把状态重置为 Pending，复用原记录 ID 重新进入分析队列，成功为 "已重新提交，等待处理"，重置失败为 "重置状态失败，请稍后重试" |

以上端点调用 Student 抛出异常时返回 502。

## 前端呈现

- 入口：学生端没有单独的“记录”页。登录后默认进入“错题”页，页内从上到下是错题上传区、“处理中”区和已确认错题；“处理中”区嵌入 `RecordList(category="pending")`，展示识别中、待老师确认和需要补拍的上传记录，没有记录时只显示一行提示。条数显示在区块标题旁；有退回或识别失败的记录时，列表上方提示“N 条需要你处理”。每条记录以卡片展示状态、图片张数、上传时间和说明：退回记录提供“处理”（打开详情），识别失败记录提供“重新拍摄”，其余状态只显示识别中或待老师确认。上传成功后刷新该列表，上传成功反馈中的“查看处理进度”滚动到该区。
- 删除记录、删除单张图片、追加图片和再次提交按钮只在记录状态为 `returned` 时于详情中显示；卡片上不提供删除。
- `returned` 记录展示 `returnReason`（教师退回原因），为空时展示 "教师已退回此记录，请重新上传"；不展示 `comments`，避免与错题根因混淆。其他状态不展示 `returnReason`。
- 打开详情时若接口返回 `success=false`，前端提示 "该记录已被处理完成"，并从列表移除该记录。

## 实现与依赖

- 控制器：`src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/UploadRecordController.cs`，状态映射在同库 `Models/MistakeUploadModels.cs` 的 `Mappings`。
- 归属校验：User Portal 的 `src/user_portal/backend/WebApi/Services/StudentOwnershipFilter.cs`。
- 下游：`IStudentHttpClient` 的上传记录方法（查询、删除、删除图片、追加、重置状态）。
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
