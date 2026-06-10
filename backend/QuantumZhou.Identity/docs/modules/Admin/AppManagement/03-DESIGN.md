# 应用注册管理 — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
backend/
├── Host/Controllers/AdminController.cs     # App 管理 API
├── Host/Models/AdminModels.cs              # 请求/响应模型
├── Domain/Services/AuditService.cs         # 审计日志
└── Database/
    ├── Entity/AppRegistrationEntity.cs
    ├── Entity/RefreshTokenEntity.cs
    └── Repositories/IRepositories.cs
```

## 关键接口签名

```csharp
[HttpGet("apps")] Task<IActionResult> GetApps();
[HttpPost("apps")] Task<IActionResult> CreateApp(AdminCreateAppRequest request);
[HttpPut("apps/{appId}/callback")] Task<IActionResult> UpdateCallback(string appId, AdminUpdateCallbackRequest request);
[HttpDelete("apps/{appId}")] Task<IActionResult> DeleteApp(string appId);
[HttpPost("apps/{appId}/reset-secret")] Task<IActionResult> ResetAppSecret(string appId);
[HttpPost("tokens/revoke")] Task<IActionResult> RevokeRefreshToken(AdminRevokeRefreshTokenRequest request);
[HttpGet("audit-logs")] Task<IActionResult> GetAuditLogs(...);
```

## 依赖的数据库表

- [app_registrations](../../database/tables/app_registrations.md)
- [refresh_tokens](../../database/tables/refresh_tokens.md)
- [audit_logs](../../database/tables/audit_logs.md)
