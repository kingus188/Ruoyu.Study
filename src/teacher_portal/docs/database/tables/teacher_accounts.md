# teacher_accounts (教师账号表)

## 字段清单

| 字段名 | 类型 | 约束 | 默认值 | 说明 |
|--------|------|------|--------|------|
| id | BIGINT | PRIMARY KEY, AUTO INCREMENT | - | 主键 |
| user_id | VARCHAR(255) | UNIQUE (WHERE user_id IS NOT NULL), NULLABLE | - | Identity Service 用户ID |
| phone | VARCHAR(20) | UNIQUE, NOT NULL | - | 手机号 |
| username | VARCHAR(255) | NULLABLE | - | 用户名 |
| created_at | TIMESTAMPTZ | NOT NULL | CURRENT_TIMESTAMP | 创建时间 |
| updated_at | TIMESTAMPTZ | NOT NULL | CURRENT_TIMESTAMP | 更新时间 |

## 索引

| 索引名 | 字段 | 类型 | 说明 |
|--------|------|------|------|
| IX_teacher_accounts_phone | phone | UNIQUE | 手机号唯一 |
| IX_teacher_accounts_user_id | user_id | UNIQUE (filtered: user_id IS NOT NULL) | 用户ID唯一（非空时） |

## 外键关系

无外键引用其他表。被 teacher_subjects.teacher_id 引用。

## 特殊说明

- user_id 允许为 NULL：支持先通过手机号创建教师账号，后续再绑定 Identity Service 用户
- 删除教师账号时，关联的 teacher_subjects 记录会被级联删除
- 代码路径：backend/Database/Entity/TeacherAccount.cs, backend/Database/TeacherDbContext.cs
