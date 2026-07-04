# 数据库迁移历史

| 日期 | Migration | 说明 |
|------|-----------|------|
| 20260704100000 | InitialCreate | 创建 `assistant_accounts` 表 + `assistant_subjects` 表（含外键级联、唯一索引） |

## 命名规则

- Migration 命名：`YYYYMMDDHHmmss_<FeatureName>.cs`
- 与 Teacher Portal 一致，使用 EF Core Migration
- DbContextFactory 支持 `appsettings.Testing.json` 配置生成
- 启动时通过 `DatabaseInitializer.InitializeAsync` 自动应用迁移
