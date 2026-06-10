# 网关用户查询 — 设计说明 (DESIGN)

## 文件结构

```
backend/Host/Controllers/GatewayController.cs
```

## 关键接口签名

```csharp
[HttpGet("users/search")] Task<IActionResult> SearchUsers(string? username, string? phone, int? page, int? pageSize);
[HttpPost("users/batch")] Task<IActionResult> GetUsersByIds(List<string>? userIds);
```

## 依赖的数据库表

- [accounts](../../database/tables/accounts.md)
- [password_credentials](../../database/tables/password_credentials.md)
- [user_logins](../../database/tables/user_logins.md)
- [app_registrations](../../database/tables/app_registrations.md)（网关验证）
