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

- 开发环境：SQLite（连接字符串：`Data Source=data/sqlite/ruoyu_teacher.db`）
- 生产环境：PostgreSQL（通过 Npgsql EF Core Provider）

## 已移除的表

当前无已移除的表。
