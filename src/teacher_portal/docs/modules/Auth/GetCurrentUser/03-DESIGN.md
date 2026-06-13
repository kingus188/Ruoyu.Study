# 获取当前用户 — 设计说明 (DESIGN)

## 文件结构

```
backend/Controllers/AuthController.cs   # Me 方法
backend/Database/TeacherDbService.cs    # IsTeacherByUserId, IsTeacherByPhone, GetSubjectsByUserId
```

## 关键接口签名

```csharp
[HttpGet("me")]
Task<IActionResult> Me(CancellationToken cancellationToken)
```

## 依赖的数据库表

- [teacher_accounts](../../database/tables/teacher_accounts.md)：通过 user_id/phone 查询教师身份
- [teacher_subjects](../../database/tables/teacher_subjects.md)：查询教师科目
