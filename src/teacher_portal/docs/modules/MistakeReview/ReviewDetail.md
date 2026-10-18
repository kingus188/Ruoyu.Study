# 审核详情（ReviewDetail）

## 目的与范围

教师在待审核列表或错题本中点击一条错题，打开详情抽屉查看源图片、AI 生成的错误根因、科目和年级，编辑后逐条确认或退回，也可以从抽屉触发 AI 重新分析。助教端复用同一个共享抽屉组件和同一组共享端点。端点由共享库 `MistakeReviewController` 提供，共享端点总览见 [MistakeReviewBff.Shared](../../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md)。

不在本能力范围内：批量审核（已移除）、待审核列表（见 [PendingReview](./PendingReview/01-FEATURE.md)）、手动补录（见 [AddMistakeItem](./AddMistakeItem.md)）和删除式退回（见 [ReturnMistake](./ReturnMistake.md)）。

## 当前契约

所有端点只对 Teacher Portal 当前在职的教师开放：非教师令牌返回 403 `STAFF_FORBIDDEN`，教师身份校验不可用时返回 503 `STAFF_CHECK_UNAVAILABLE`，规则见 [教职 Portal 的共享错题端点授权](../../../../ruoyu.common/docs/authentication.md#教职-portal-的共享错题端点授权)。

| 端点 | 当前行为 |
|---|---|
| `GET /api/mistake/{id}` | 返回单条详情：`studentId`、`subject`/`subjectName`、`grade`/`gradeName`、`rootCause`、`sourceUploadId`、`reviewStatus`、`createdAt`、首图 `imageUrl`/`thumbnailUrl`、全部 `imageUrls`/`thumbnailUrls` 和含边界框的 `sourceRegions`。错题不存在返回 404 `错题不存在`。教师未分配科目，或错题科目不在教师的授权科目内，返回 403 `MISTAKE_SUBJECT_FORBIDDEN`；未分配科目时不调用 Mistake |
| `POST /api/mistake/review-item` | `reviewStatus` 只能为 2（确认）或 3（退回），退回必须带非空 `returnReason`，否则 400。可同时提交编辑后的 `rootCause`、`grade`、`subject`。教师未分配科目、请求的 `subject` 不在授权科目内、或读取到的错题当前科目不在授权科目内时，返回 403 `MISTAKE_SUBJECT_FORBIDDEN`，不调用审核写入（IKMMZ1）；无论是否带 `subject` 都会读取错题，错题不存在返回 404。授权科目之间的改科目仍允许，抽屉把 403 响应中的 `message` 作为提示显示。受管退回尚未完成时返回 200 `success=false` "退回处理中，请稍后重试"，只有终态完成才返回 `success=true` |
| `GET /api/mistake/review-detail/{sourceUploadId}` | 返回该上传下的错题条目，只包含教师授权科目内的条目（同一次上传可能混有多个科目）。教师未分配科目返回 403 `MISTAKE_SUBJECT_FORBIDDEN` 且不调用 Mistake。当前三个 Portal 前端都不调用此端点 |

AI 重新分析的端点契约（含“始终按错题本身所属学生发起”）见 [MistakeReviewBff.Shared](../../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md#reanalyze-端点的-studentid-要求)。

失败与取消：调用 Mistake 失败遵循 [共享 Mistake 失败/取消边界](../../../../ruoyu.common/docs/bff-shared/MistakeBff.HttpClients.md)：应用层 400/409 返回对应状态码和固定提示，其余失败返回安全 502；调用方取消请求时取消直接透传。

## 前端呈现

- 共享组件 `src/ruoyu.common/frontend/shared/components/data/ReviewDetail.vue`（`BaseDrawer` 抽屉），Teacher Portal 与 Assistant Portal 共用。
- 打开时调用 `GET /api/mistake/{id}`；HTTP 失败（含 403）时提示“加载详情失败 (HTTP 状态码)”。
- 支持大图上一张/下一张和缩略图条；根因为可编辑文本框，科目和年级为下拉选择。
- 确认直接提交；退回先弹窗要求填写原因，原因为空时不提交。提交时总是带上当前编辑的 `subject`、`grade` 和 `rootCause`。只有 `success=true` 才提示成功、刷新列表并关闭抽屉，否则显示返回的提示。

## 实现与依赖

- 端点：`src/ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared/MistakeReviewController.cs` 的 `GetMistake`、`ReviewItem`、`ReviewDetail`。
- 授权科目：`TeacherSubjectResolver`（`teacher_subjects` 表）；教师身份：Portal 注册的共享 `StaffPortalAuthorizationFilter` 与 `TeacherRoleStore`。
- 下游：`IMistakeHttpClient` 的 `GetMistakeItemAsync`、`ReviewMistakeItemAsync`、`GetMistakeItemsByUploadAsync`。

## 验证

- 端点行为与科目规则：`src/ruoyu.common/test/Ruoyu.Study.MistakeReviewBff.Shared.Tests/MistakeReviewControllerTests.cs`、`MistakeReviewSubjectRuleTests.cs`。
- 实际 Teacher Portal Program 的教师身份校验：`src/teacher_portal/backend/Tests/SharedMistakeStaffAuthorizationTests.cs`；共享 Mistake 失败、取消、并发与断连场景：`src/teacher_portal/backend/Tests/MistakePortalBoundaryTests.cs`（场景定义在 `src/ruoyu.common/test/Shared/`）。

```bash
dotnet test src/ruoyu.common/test/Ruoyu.Study.MistakeReviewBff.Shared.Tests/Ruoyu.Study.MistakeReviewBff.Shared.Tests.csproj --configuration Release
dotnet test src/teacher_portal/backend/TeacherPortal.sln --configuration Release
```
