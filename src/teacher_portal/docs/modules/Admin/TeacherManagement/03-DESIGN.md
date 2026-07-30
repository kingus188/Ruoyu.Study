# 教师管理 — 设计说明 (DESIGN)

## 文件结构

```
backend/Controllers/AdminController.cs   # GetTeachers, AddTeacher, AddTeacherByUserId, RemoveTeacher, RemoveTeacherByUserId
backend/Database/TeacherDbService.cs    # GetTeachersPage, AddTeacher, AddTeacherByUserId, RemoveTeacher, RemoveTeacherByUserId, GetByPhone, GetByUserId
```

## 关键接口签名

```csharp
[HttpGet("teachers")] IActionResult GetTeachers(string? keyword, int? subject, int page = 1, int pageSize = 20)
[HttpPost("teachers")] IActionResult AddTeacher(AddTeacherRequest request)
[HttpPost("teachers/by-user")] IActionResult AddTeacherByUserId(AddTeacherByUserIdRequest request)
[HttpDelete("teachers/by-user/{userId}")] IActionResult RemoveTeacherByUserId(string userId)
[HttpDelete("teachers/{phone}")] IActionResult RemoveTeacher(string phone)
```

## 依赖的数据库表

- [teacher_accounts](../../../database/tables/teacher_accounts.md)
- [teacher_subjects](../../../database/tables/teacher_subjects.md)

## 关键设计决策

1. **Admin 接口使用 JWT 认证（`[Authorize(Roles="admin")]`）**：不再使用 `AllowAnonymous` + `X-Admin-Key` 静态密钥，改为依赖 Identity 签发的 JWT（通过 admin_portal 的 callback 注入 `role:admin`）
2. **级联删除**：删除教师时 EF Core 自动级联删除关联科目
3. **真实分页**：`TeacherDbService.GetTeachersPage` 在 `IQueryable` 上依次应用关键词/学科过滤、`Count()`、稳定倒序排序、`Skip()` 和 `Take()`；Controller 返回 `total/page/pageSize`，Admin Portal 前端不得再次切片
