# 手动补录错题（AddMistakeItem）

## 目的与范围

教师端通过共享错题审核 BFF 为指定学生补录一条错题，并把源图片区域一并提交给 Mistake Service。本能力不负责上传图片或自动识别题目。

## 当前契约

| 项目 | 当前行为 |
|---|---|
| 方法与路径 | `POST /api/mistake/add-item` |
| 认证 | 需要 Teacher Portal 当前在职的教师：非教师令牌返回 403 `STAFF_FORBIDDEN`，教师身份校验不可用时返回 503 `STAFF_CHECK_UNAVAILABLE`（[规则](../../../../ruoyu.common/docs/authentication.md#教职-portal-的共享错题端点授权)） |
| 科目 | 请求的 `subject` 不在教师授权科目内（含未分配科目）时返回 403 `{ "success": false, "errorCode": "MISTAKE_SUBJECT_FORBIDDEN", "message": "您没有该科目的查看权限" }`，不调用 Mistake Service |
| 请求 DTO | `studentId`、`subject`、`grade`、`sourceUploadId`、`sourceRegions`，以及可选的 `questionNumber`、`questionText`、`studentAnswer`、`comments` |
| 实际下游字段 | 当前控制器转发 `studentId`、`subject`、`grade`、`sourceUploadId`、`comments` 和 `sourceRegions`；其中 `comments` 作为下游 `rootCause` |
| 成功响应 | HTTP 200，`{ "success": true, "id": "<mistake-id>" }` |
| 未捕获异常 | HTTP 502 |

`sourceRegions` 中每项包含 `sourceImagePath`，可选 `boundingBox`（`x1`、`y1`、`x2`、`y2`）。

当前共享 HTTP Client 会把 Mistake Service 的非成功响应或网络异常映射为空结果，控制器不会额外校验空 `id`。因此调用方不能把 HTTP 200 单独视为错题已成功落库，还应检查 `id`。

## 实现与依赖

- Teacher Portal 引用 `Ruoyu.Study.MistakeReviewBff.Shared`，端点实现在 `MistakeReviewController.AddItem`。
- 控制器通过 `IMistakeHttpClient.AddMistakeItemAsync` 调用 Mistake Service 的 `POST /api/mistakes`。
- DTO 位于 `Ruoyu.Study.MistakeReviewBff.Shared/Models/MistakeReviewModels.cs`。
- 共享端点总览见 [MistakeReviewBff.Shared](../../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md)。

## 验证

共享库测试
`src/ruoyu.common/test/Ruoyu.Study.MistakeReviewBff.Shared.Tests/MistakeReviewControllerTests.cs`
中的 `AddItem_CreatesMistake` 覆盖成功转发与返回 ID，`MistakeReviewSubjectRuleTests.cs` 覆盖科目拒绝；实际 Teacher Portal Program 的教师身份校验见
`src/teacher_portal/backend/Tests/SharedMistakeStaffAuthorizationTests.cs`。

```bash
dotnet test src/ruoyu.common/test/Ruoyu.Study.MistakeReviewBff.Shared.Tests/Ruoyu.Study.MistakeReviewBff.Shared.Tests.csproj --configuration Release
```
