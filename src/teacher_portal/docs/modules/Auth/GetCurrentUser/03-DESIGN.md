# 获取当前用户 — 设计说明 (DESIGN)

> **共享库文档引用**：Me 端点中的学生列表拉取由共享库 `Ruoyu.Study.PortalAuthBff.Shared` 提供（`IStudentInfoFetcher.FetchAsync`），单一事实源位于 [common BFF 共享库文档 — PortalAuthBff](../../../../../services/ruoyu.common/docs/bff-shared/PortalAuthBff.md)。本文档仅保留 teacher_portal 视角的设计取舍（教师身份 DB 回退、科目注入）。

## 文件结构

```
backend/Controllers/AuthController.cs   # Me 方法（teacher_portal 子类）
backend/Database/TeacherDbService.cs    # IsTeacherByUserId, IsTeacherByPhone, GetSubjectsByUserId
backend/Services/TeacherRoleStore.cs   # IRoleStore 实现
```

## 关键接口签名

```csharp
[HttpGet("me")]
Task<IActionResult> Me(CancellationToken cancellationToken)
// 内部调用 IStudentInfoFetcher.FetchAsync(userId) 拉取学生列表 [共享库]
// 内部调用 TeacherRoleStore.IsRoleByUserIdAsync 回退校验 [本地 DB]
```

## 依赖的数据库表

- [teacher_accounts](../../database/tables/teacher_accounts.md)：通过 user_id/phone 查询教师身份
- [teacher_subjects](../../database/tables/teacher_subjects.md)：查询教师科目
