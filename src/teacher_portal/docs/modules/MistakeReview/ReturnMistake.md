# 退回错题（ReturnMistake）

## 目的与范围

教师端通过共享错题审核 BFF 删除一条已存在的错题，并尽力把对应的学生上传记录标记为已退回。本能力只处理单条错题。

## 当前契约

| 项目 | 当前行为 |
|---|---|
| 方法与路径 | `POST /api/mistake/{id}/return?studentId=<student-id>` |
| 认证 | 需要 Teacher Portal 当前在职的教师：非教师令牌返回 403 `STAFF_FORBIDDEN`，教师身份校验不可用时返回 503 `STAFF_CHECK_UNAVAILABLE`（[规则](../../../../ruoyu.common/docs/authentication.md#教职-portal-的共享错题端点授权)） |
| 请求体 | `{ "returnReason": "<optional reason>" }` |
| 缺少错题 ID 或查询参数 `studentId` | HTTP 400，`success=false` |
| 教师未分配科目 | HTTP 403 `MISTAKE_SUBJECT_FORBIDDEN`，不调用 Mistake Service |
| 错题不存在 | HTTP 200，`success=false` |
| 错题科目不在教师授权科目内 | HTTP 403 `{ "success": false, "errorCode": "MISTAKE_SUBJECT_FORBIDDEN", "message": "您没有该科目的查看权限" }`，不删除、不标记 |
| 缺少源上传记录 ID 或错题缺少所属学生 | HTTP 400，`success=false` |
| 删除错题失败 | HTTP 200，`success=false` |
| 成功响应 | HTTP 200，`{ "success": true, "message": "退回成功" }` |
| 未捕获异常 | HTTP 502 |

## 实现与一致性边界

端点实现在 `Ruoyu.Study.MistakeReviewBff.Shared` 的
`MistakeReviewController.ReturnMistake`，顺序为：

1. 校验查询参数 `studentId` 非空，并取得教师授权科目；
2. 从 Mistake Service 查询错题，检查错题科目在授权科目内，并取得 `sourceUploadId` 和错题所属学生；
3. 从 Mistake Service 删除错题；
4. 调用 Student Service，把该错题所属学生的上传记录标记为已退回；
5. 返回成功。

查询参数 `studentId` 为兼容保留且仍必填，但它不决定标记哪个学生的记录：第 4 步始终使用第 2 步读到的错题所属学生，因此不能借此标记其他学生的上传记录。

第 4 步是 best-effort：Student Service 调用失败时记录警告，但不撤销已经完成的错题删除，也不改变成功响应。受管错题的持久退回方案已由
[ADR-0017](../../../../../docs/adr/0017-managed-mistake-durable-return.md) 采纳；本共享端点中的删除后标记步骤仍遵循上述 best-effort 边界。

共享端点和 DTO 总览见
[MistakeReviewBff.Shared](../../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md)。

## 验证

共享库测试
`src/ruoyu.common/test/Ruoyu.Study.MistakeReviewBff.Shared.Tests/MistakeReviewControllerTests.cs`
中的 `ReturnMistake_ReturnsSuccess` 覆盖查询、删除、标记上传记录和成功响应的主路径；`MistakeReviewSubjectRuleTests.cs` 覆盖科目拒绝与按错题所属学生标记；实际 Teacher Portal Program 的教师身份校验见
`src/teacher_portal/backend/Tests/SharedMistakeStaffAuthorizationTests.cs`。

```bash
dotnet test src/ruoyu.common/test/Ruoyu.Study.MistakeReviewBff.Shared.Tests/Ruoyu.Study.MistakeReviewBff.Shared.Tests.csproj --configuration Release
```
