# 数据库迁移历史

| 日期 | Migration | 说明 |
|------|-----------|------|
| 20260704100000 | InitialCreate | 创建 `assistant_accounts` 表 + `assistant_subjects` 表（含外键级联、唯一索引） |
| 20261106203830 | AddLoginQuotes | 创建 `login_quote` 表（助教登录页激励语轮换池，`text` 唯一）；Down 删除该表并丢失轮换池，旧版本程序忽略该表 |

## 命名规则

- Migration 命名：`YYYYMMDDHHmmss_<FeatureName>.cs`
- 与 Teacher Portal 一致，使用 EF Core Migration
- DbContextFactory 支持 `appsettings.Testing.json` 配置生成
- 启动时通过 `DatabaseInitializer.InitializeAsync` 自动应用迁移
