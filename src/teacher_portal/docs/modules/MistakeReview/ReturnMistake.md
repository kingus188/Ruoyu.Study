# 退回错题（ReturnMistake）

## 目的与范围

教师端通过共享错题审核 BFF 删除一条已存在的错题，并尽力把对应的学生上传记录标记为已退回。本能力只处理单条错题。

## 当前契约

| 项目 | 当前行为 |
|---|---|
| 方法与路径 | `POST /api/mistake/{id}/return?studentId=<student-id>` |
| 认证 | Teacher Portal 的全局授权策略要求已认证用户 |
| 请求体 | `{ "returnReason": "<optional reason>" }` |
| 缺少错题 ID 或学生 ID | HTTP 400，`success=false` |
| 错题不存在 | HTTP 200，`success=false` |
| 缺少源上传记录 ID | HTTP 400，`success=false` |
| 删除错题失败 | HTTP 200，`success=false` |
| 成功响应 | HTTP 200，`{ "success": true, "message": "退回成功" }` |
| 未捕获异常 | HTTP 502 |

## 实现与一致性边界

端点实现在 `Ruoyu.Study.MistakeReviewBff.Shared` 的
`MistakeReviewController.ReturnMistake`，顺序为：

1. 从查询参数读取 `studentId`；
2. 从 Mistake Service 查询错题并取得 `sourceUploadId`；
3. 从 Mistake Service 删除错题；
4. 调用 Student Service，把上传记录标记为已退回；
5. 返回成功。

第 4 步是 best-effort：Student Service 调用失败时记录警告，但不撤销已经完成的错题删除，也不改变成功响应。跨资源失败补偿方案仍待决定，见
[PD-008 错题退回的跨资源一致性](../../../../../docs/pending-decisions.md#pd-008-错题退回的跨资源一致性)。

共享端点和 DTO 总览见
[MistakeReviewBff.Shared](../../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md)。

## 验证

共享库测试
`src/ruoyu.common/test/Ruoyu.Study.MistakeReviewBff.Shared.Tests/MistakeReviewControllerTests.cs`
中的 `ReturnMistake_ReturnsSuccess` 覆盖查询、删除、标记上传记录和成功响应的主路径。

```bash
dotnet test src/ruoyu.common/test/Ruoyu.Study.MistakeReviewBff.Shared.Tests/Ruoyu.Study.MistakeReviewBff.Shared.Tests.csproj --configuration Release
```
