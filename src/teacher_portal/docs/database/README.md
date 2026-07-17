# 数据库文档

> 本目录是数据库结构的唯一事实源。模块文档只引用，不重复。

## 表清单

| 表名 | 说明 | 详细文档 |
|------|------|----------|
| teacher_accounts | 教师账号表 | [teacher_accounts.md](./tables/teacher_accounts.md) |
| teacher_subjects | 教师科目表 | [teacher_subjects.md](./tables/teacher_subjects.md) |

## 实体关系概述

```
teacher_accounts (1) ----< (N) teacher_subjects
```

- 一个教师可以有多个科目（一对多）
- 删除教师时级联删除其科目记录

详细关系图见 [relations.md](./relations.md)。

## 迁移历史

见 [migrations.md](./migrations.md)。

## 数据库类型

- 开发环境：PostgreSQL（默认，`Host=localhost;Port=5432;Database=ruoyu_study_teacher;Username=phil`）或 SQLite（`Data Source=data/sqlite/ruoyu_teacher.db`）
- 生产环境：PostgreSQL（通过 Npgsql EF Core Provider，连接串由 Consul `PostgreSql:*` 与本地 `Database:Name` 经 `SharedPostgreSqlConnectionStringFactory.BuildOrFallback` 合成）

数据库类型判定：连接串包含 `Host=` 或 `Server=` → PostgreSQL，否则 SQLite。详见 [development/LocalSetup.md](../development/LocalSetup.md#数据库连接策略)。

## 已移除的表

当前无已移除的表。

## 引用方式

模块文档中引用数据库表时，使用相对链接指向本目录：
- 表结构：`[teacher_accounts](../../database/tables/teacher_accounts.md)`（从 modules/ 引用时）
- 迁移历史：`[migrations.md](../../database/migrations.md)`
