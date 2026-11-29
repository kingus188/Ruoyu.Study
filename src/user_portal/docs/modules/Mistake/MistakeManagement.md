# 错题管理（MistakeManagement）

## 目的与范围

学生在 User Portal 的“错题”页中查看已确认的错题列表和详情，并删除尚未确认的错题。端点由 User Portal 本地 `MistakeController` 提供，不属于共享库；下游错题服务由外部仓库 [Emenda](https://github.com/philfanzhou/Emenda) 提供（ADR-0031，18 个业务端点 wire 合同不变），本 Portal 经 `MistakeService:Url` + `MistakeService:ApiKey` 调用。请求与响应示例见 [User Portal API — 错题相关 API](../../api.md#错题相关-api)。

不在本能力范围内：错题创建（由 Student 识别流程或教师补录产生）、错题审核（Teacher Portal，见 [MistakeReviewBff.Shared](../../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md)）、错题练习和根因分析。

## 当前契约

| 端点 | 当前行为 |
|---|---|
| `GET /api/mistake/list` | 必填查询参数 `studentId`，缺少时返回 400 "缺少学生ID"。支持 `page`、`pageSize`（默认 10，最大 50），`subject` 与 `grade` 使用数字编码，非正数或无法解析时视为不筛选。只返回 `ReviewStatus=Confirmed` 的错题；每条含 `id`、`subject`/`subjectName`、`grade`/`gradeName`、缩略图与图片 URL、`description`（即 `rootCause`） |
| `GET /api/mistake/{id}` | 返回错题详情，含全部 `imageUrls`/`thumbnailUrls`、学科与年级名称和 `description`；错题不存在时为 200 `success=false` "错题不存在或无权操作" |
| `DELETE /api/mistake/{id}` | 先读取错题：不存在为 200 `success=false` "错题不存在或无权操作"；已确认为 "该错题已确认，无法删除"；否则调用 Mistake 删除，成功为 "删除成功"，Mistake 返回失败为 "删除错题失败" |

学生归属：list 只接受当前账户可访问的学生，并只转发服务端规范学生 ID；get 和 delete 在读取错题后立即检查其所属学生，不属于当前账户时返回 403 `STUDENT_FORBIDDEN`。这一检查在“已确认”判断之前，因此他人错题既不会被删除，也不会透露是否已确认。学生信息服务失败或令牌缺少账户 ID 时同样拒绝。完整规则见 [学生归属校验](../../api.md#学生归属校验)。

图片 URL：BFF 从错题的 `sourceRegions` 取不重复的源图片路径，拼接为 `/api/image?path=...&size=small|medium`，由共享图片代理返回预签名地址。

失败与取消：调用 Mistake 失败时遵循 [共享 Mistake 失败/取消边界](../../../../ruoyu.common/docs/bff-shared/MistakeBff.HttpClients.md)：应用层 400/409 返回对应状态码和固定提示，其余失败返回 502；调用方取消请求时取消直接透传。

## 前端呈现

- 入口：“错题”是学生端登录后的默认一级页。页面从上到下是错题上传区（试卷、校内作业、错题本都可以拍，见 [图片上传](../Image/ImageUpload.md)）、“处理中”区（尚未确认的上传记录，见 [上传记录管理](../UploadRecord/UploadRecordManagement.md#前端呈现)）和已确认错题列表。
- 学生开通两个及以上学科时，错题本显示学科筛选条并默认选中第一个学科；只开通一个学科时不显示筛选条，查询时自动带上该学科；未开通学科时不带 `subject`。
- 列表与详情展示 `description`（错题根因），为空时不显示占位文字。

### Archived worksheet detail

The archive opens the authorized single-item detail. The adapter reads the question text from the unified `content` of Emenda's mistake-http-v7 (any source). It maps the statement to `questionText` and exposes `studentAnswer`, `referenceAnswer`, `explanation`, and `evidence`; Emenda withholds extraction text unless the item is pending review or confirmed. The existing `description` carries the reviewer cause independently. Availability of worksheet text depends on the upstream contract and stored item. The recap displays saved content immediately on opening, with both answers, evidence and the full solution. A retained worksheet can supply the original judgment, including a correct answer collected on request. Missing worksheets leave saved analysis readable. Conversation details can include knowledge points, attempts and current saved analysis.

Select a confirmed card to open its detail drawer. Selecting the thumbnail opens the image preview directly. At viewport widths of 768px and above, the drawer fits its content with the current image on the left and record details on the right. Narrower screens stack the image above the record. For multiple images, the thumbnail strip and page controls share a row below the preview. The preview frame is sized by the layout. Each image fits in full, so switching between landscape and portrait keeps the controls and record details in place. The record displays available question, answer, evidence, explanation and cause fields, followed by subject and grade tags. A failed detail read offers a retry.

## 实现与依赖

- 控制器：`src/user_portal/backend/WebApi/Controllers/MistakeController.cs`；响应模型在 `src/user_portal/backend/WebApi/Models/AuthModels.cs`。
- 归属校验：`src/user_portal/backend/WebApi/Services/StudentAuthorizationService.cs`。
- 下游：`IMistakeHttpClient` 的 `GetMistakeItemListAsync`、`GetMistakeItemAsync`、`DeleteMistakeItemAsync`。
- 前端：`src/user_portal/frontend/src/components/RecordList.vue`、`RecordDetail.vue`。

## 验证

- 控制器行为与归属校验：`src/user_portal/backend/Tests/MistakeControllerTests.cs`。
- 共享 Mistake 失败、取消、并发与断连场景：`src/user_portal/backend/Tests/MistakePortalBoundaryTests.cs`（场景定义在 `src/ruoyu.common/test/Shared/`）。

```bash
dotnet test src/user_portal/backend/UserPortal.sln --configuration Release
```
