# 过期数据自动清理 — 设计说明 (DESIGN)

## 文件结构

```
backend/Domain/CleanupWorker.cs
```

## 关键接口签名

```csharp
public class CleanupWorker : BackgroundService {
    protected override async Task ExecuteAsync(CancellationToken stoppingToken);
}
```

## 数据保留策略

| 数据类型 | 保留期 | 清理方法 |
|----------|--------|----------|
| RefreshToken | 过期后 | RemoveExpiredAndRevokedAsync |
| AppRegistration | 过期后 | DeactivateExpiredCallbacksAsync |
| SecurityKey | 过期且非活跃 | RemoveExpiredInactiveAsync |
| LoginAttempt | >1 天 | RemoveExpiredAsync |
| LoginHistory | >90 天 | RemoveOlderThanAsync |
| AuditLog | >365 天 | RemoveOlderThanAsync |
