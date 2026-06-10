# 身份回调 — 设计说明 (DESIGN)

## 文件结构

```
backend/Controllers/AuthController.cs   # Callback 方法
backend/Database/TeacherDbService.cs    # IsTeacherByUserId
```

## 关键接口签名

```csharp
[HttpPost("callback")]
[AllowAnonymous]
IActionResult Callback(CallbackRequest request)
```

## 数据流

```
Identity Service
  │
  └─ POST /api/auth/callback { user_id }
       └─ TeacherDbService.IsTeacherByUserId → CallbackResponse { roles }
```

## 依赖的数据库表

- [teacher_accounts](../../database/tables/teacher_accounts.md)：通过 user_id 查询
