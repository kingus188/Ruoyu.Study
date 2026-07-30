# 身份用户管理 — 设计说明 (DESIGN)

## 文件结构

```
backend/Controllers/AdminController.cs   # SearchIdentityUsers, GrantTeacherRole, RevokeTeacherRole
```

## 关键接口签名

```csharp
[HttpGet("identity-users")] Task<IActionResult> SearchIdentityUsers(string? keyword, int? page, int? pageSize)
[HttpPost("identity-users/{userId}/grant-teacher")] Task<IActionResult> GrantTeacherRole(string userId, GrantTeacherRequest? request)
[HttpPost("identity-users/{userId}/revoke-teacher")] IActionResult RevokeTeacherRole(string userId)
```

## 数据流

```
AdminController.SearchIdentityUsers
  └─ HTTP GET IdentityService /api/gateway/users/search → 标注 isTeacher

AdminController.GrantTeacherRole
  ├─ HTTP POST IdentityService /api/gateway/users/batch → 获取 phone/displayName
  └─ TeacherDbService.AddTeacherByUserId → 创建教师记录

AdminController.RevokeTeacherRole
  └─ TeacherDbService.RemoveTeacherByUserId → 删除教师记录
```

## 依赖的数据库表

- [teacher_accounts](../../../database/tables/teacher_accounts.md)
