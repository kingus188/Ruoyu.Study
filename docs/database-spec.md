# 数据库设计总览

本文档是数据库设计的总索引，详细文档请参考各项目：

## 目录
- [数据库清单](#数据库清单)
- [项目文档索引](#项目文档索引)

---

## 数据库清单

| 数据库名称 | 用途 | 数据库类型 | 服务名称 | 详细文档 |
|-----------|------|-----------|---------|---------|
| `ruoyu_identity` | 用户身份认证 | PostgreSQL/SQLite | QuantumZhou.Identity | [QuantumZhou.Identity/docs/Database.md](../backend/QuantumZhou.Identity/docs/Database.md) |
| `ruoyu_student` | 学生档案与学习记录 | PostgreSQL | ruoyu.student | [ruoyu.student/docs/database.md](../backend/ruoyu.student/docs/database.md) |
| `ruoyu_questionbank` | 题库与知识点 | PostgreSQL | ruoyu.questionBank | [ruoyu.questionBank/docs/database.md](../backend/ruoyu.questionBank/docs/database.md) |
| `ruoyu_mistake` | 错题本 | PostgreSQL | ruoyu.mistake | [ruoyu.mistake/docs/database.md](../backend/ruoyu.mistake/docs/database.md) |
| `ruoyu_homework` | 作业管理 | SQLite | ruoyu.homework | (待补充) |
| `ruoyu_vocabulary` | 词汇本 | SQLite | ruoyu.vocabulary | (待补充) |
| `ruoyu_teacher` | 教师账户管理 | PostgreSQL | Teacher Portal | [teacher_portal/docs/database.md](../teacher_portal/docs/database.md) |
| `ruoyu_admin` | 管理员审计 | PostgreSQL | Admin Portal | (见 Admin Portal 文档) |

---

## 项目文档索引

| 项目 | 文档位置 |
|------|---------|
| Identity 数据库 | [backend/QuantumZhou.Identity/docs/Database.md](../backend/QuantumZhou.Identity/docs/Database.md) |
| Student 数据库 | [backend/ruoyu.student/docs/database.md](../backend/ruoyu.student/docs/database.md) |
| QuestionBank 数据库 | [backend/ruoyu.questionBank/docs/database.md](../backend/ruoyu.questionBank/docs/database.md) |
| Mistake 数据库 | [backend/ruoyu.mistake/docs/database.md](../backend/ruoyu.mistake/docs/database.md) |
| Teacher Portal 数据库 | [teacher_portal/docs/database.md](../teacher_portal/docs/database.md) |

---

## 设计规范

### 命名规范
- 表名：snake_case（如 `teacher_accounts`）
- 字段名：snake_case（如 `created_at`）
- 主键：`id`（UUID 或自增）
- 外键：`{table}_id`

### 通用字段规范
| 字段 | 类型 | 说明 |
|------|------|------|
| `created_at` | TIMESTAMPTZ | 创建时间 |
| `updated_at` | TIMESTAMPTZ | 更新时间 |
| `is_active` | BOOLEAN | 是否活跃 |
| `is_deleted` | BOOLEAN | 软删除标记 |
