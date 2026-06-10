# 用户昵称管理 — 设计说明 (DESIGN)

## 文件结构

```
backend/Host/Controllers/ProfileController.cs
```

## 关键接口签名

```csharp
[HttpGet("me")] Task<IActionResult> GetProfile();
[HttpPatch("nickname")] Task<IActionResult> UpdateNickname(UpdateProfileNicknameRequest request);
```

## 依赖的数据库表

- [accounts](../../database/tables/accounts.md)
