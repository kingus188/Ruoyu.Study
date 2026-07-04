# Assistant Portal 数据库

## 概览

| 项 | 值 |
|----|----|
| 数据库类型 | PostgreSQL 15 |
| 数据库名称 | `ruoyu_assistant` |
| 字符集 | UTF-8 |
| 时区 | UTC（TIMESTAMPTZ） |
| 初始化方式 | EF Core Migration（与 Teacher Portal 一致） |

## 表清单

| 表名 | 用途 | 文档 |
|------|------|------|
| `assistant_accounts` | 助教账户事实表 | [tables/assistant_accounts.md](./tables/assistant_accounts.md) |

## 数据主责

- **Assistant Portal 拥有**：`assistant_accounts` 全部读写权限
- **不拥有**：教师数据（在 `ruoyu_teacher.teacher_accounts`）、学生数据（在 `ruoyu_study_student`）、错题数据（在 `ruoyu_study_mistake`）

## 子文档

| 文档 | 内容 |
|------|------|
| [tables/](./tables/) | 表结构详细文档 |
| [migrations.md](./migrations.md) | 迁移历史 |
| [relations.md](./relations.md) | 关联关系 |
