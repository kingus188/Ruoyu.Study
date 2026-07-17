# Assistant Portal 数据库

## 概览

| 项 | 值 |
|----|----|
| 数据库类型 | PostgreSQL 15（生产）/ SQLite（开发兜底） |
| 数据库名称 | `ruoyu_study_assistant` |
| 连接字符串配置键 | `ConnectionStrings:Default`（dev 兜底）/ Consul `PostgreSql:*` + `Database:Name`（生产合成） |
| 字符集 | UTF-8 |
| 时区 | UTC（TIMESTAMPTZ） |
| 初始化方式 | EF Core Migration（与 Teacher Portal 一致） |

## 数据库连接策略

通过 `SharedPostgreSqlConnectionStringFactory.BuildOrFallback` 组装连接串：Consul 的 `PostgreSql:Host/Port/Username/Password` 与本地 `Database:Name=ruoyu_study_assistant` 合成 PostgreSQL 连接串；未配置 Consul 时回退到本地 `ConnectionStrings:Default`。连接串包含 `Host=` / `Server=` → PostgreSQL，否则 SQLite。详见 [development/LocalSetup.md](../development/LocalSetup.md#数据库连接策略)。

## 表清单

| 表名 | 用途 | 文档 |
|------|------|------|
| `assistant_accounts` | 助教账户事实表 | [tables/assistant_accounts.md](./tables/assistant_accounts.md) |
| `assistant_subjects` | 助教分配科目表（与教师 teacher_subjects 一致） | [tables/assistant_subjects.md](./tables/assistant_subjects.md) |

## 数据主责

- **Assistant Portal 拥有**：`assistant_accounts` / `assistant_subjects` 全部读写权限
- **不拥有**：教师数据（在 `ruoyu_study_teacher.teacher_accounts` / `teacher_subjects`）、学生数据（在 `ruoyu_study_student`）、错题数据（在 `ruoyu_study_mistake`）

## 子文档

| 文档 | 内容 |
|------|------|
| [tables/](./tables/) | 表结构详细文档 |
| [migrations.md](./migrations.md) | 迁移历史 |
| [relations.md](./relations.md) | 关联关系 |
