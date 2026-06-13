# 教师身份检查 — 设计说明 (DESIGN)

## 文件结构

```
backend/Controllers/AuthController.cs   # CheckTeacher 方法
backend/Database/TeacherDbService.cs    # IsTeacherByUserId, IsTeacherByPhone
```

## 关键接口签名

```csharp
[HttpGet("check-teacher")]
[AllowAnonymous]
IActionResult CheckTeacher()
```

## 依赖的数据库表

- [teacher_accounts](../../database/tables/teacher_accounts.md)：通过 user_id 或 phone 查询
