# 审计日志记录 — 设计说明 (DESIGN)

## 文件结构

```
backend/Domain/Services/AuditService.cs
backend/Domain/Services/IAuditService.cs
```

## 关键接口签名

```csharp
public interface IAuditService {
    Task RecordLoginAsync(Guid? accountId, string username, string authMethod, string eventType,
        string? clientIp, string? userAgent, string? failureReason = null,
        string? appId = null, string? correlationId = null);
    Task RecordActionAsync(string action, string targetType, string targetId,
        Guid? actorId, string? actorName, string? description, string? clientIp = null,
        string? correlationId = null, object? before = null, object? after = null);
}
```

## 依赖的数据库表

- [login_histories](../../database/tables/login_histories.md)
- [audit_logs](../../database/tables/audit_logs.md)
