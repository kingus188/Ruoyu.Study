# 数据库迁移历史

| 日期 | Migration | 说明 |
|------|-----------|------|
| （待实现） | InitialCreate | 创建 `assistant_accounts` 表 |

## 命名规则

- Migration 命名：`YYYYMMDDHHmmss_<FeatureName>.cs`
- 与 Teacher Portal 一致，使用 EF Core Migration
- DbContextFactory 支持 `appsettings.Testing.json` 配置生成
