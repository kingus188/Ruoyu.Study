# 学生档案管理 - 数据库设计文档

## 1. 概述

学生档案管理模块负责管理学生的基础信息，包括姓名、年级等核心数据。

## 2. 数据表设计

### 2.1 student_profile（学生档案表）

存储学生的基本档案信息。

| 字段名 | 类型 | 约束 | 说明 |
|--------|------|------|------|
| id | UUID | PRIMARY KEY | 唯一标识符 |
| name | VARCHAR(100) | NOT NULL | 学生姓名 |
| grade | INT | NOT NULL | 年级（1-12） |
| created_at | TIMESTAMP | NOT NULL | 创建时间 |
| updated_at | TIMESTAMP | NOT NULL | 更新时间（并发控制） |

**索引设计：**
- `idx_student_profile_name` ON (name)

**设计说明：**
- name 字段支持按姓名查询
- updated_at 使用 ConcurrencyCheck 特性实现乐观并发控制

## 3. Grade 枚举

| 值 | 枚举 | 说明 |
|----|------|------|
| 0 | GRADE_UNSPECIFIED | 未指定 |
| 1 | GRADE_PRIMARY_1 | 小学一年级 |
| 2 | GRADE_PRIMARY_2 | 小学二年级 |
| 3 | GRADE_PRIMARY_3 | 小学三年级 |
| 4 | GRADE_PRIMARY_4 | 小学四年级 |
| 5 | GRADE_PRIMARY_5 | 小学五年级 |
| 6 | GRADE_PRIMARY_6 | 小学六年级 |
| 7 | GRADE_MIDDLE_1 | 初一 |
| 8 | GRADE_MIDDLE_2 | 初二 |
| 9 | GRADE_MIDDLE_3 | 初三 |
| 10 | GRADE_HIGH_1 | 高一 |
| 11 | GRADE_HIGH_2 | 高二 |
| 12 | GRADE_HIGH_3 | 高三 |

## 4. ER 图

```
┌─────────────────────────────────────┐
│     student_profile                 │
│  (学生档案表)                       │
│                                     │
│  • id (PK)                         │
│  • name                            │
│  • grade                           │
│  • created_at                       │
│  • updated_at                       │
└───────┬─────────────────────────────┘
        │
        │ 1:N
        ▼
┌─────────────────────────────────────┐
│    student_user_mapping              │
│  (学生用户映射表)                    │
└───────┬─────────────────────────────┘
        │
        │ 1:N
        ▼
┌─────────────────────────────────────┐
│    student_open_subjects            │
│  (学生开放科目表)                    │
└─────────────────────────────────────┘
        │
        │ 1:N
        ▼
┌─────────────────────────────────────┐
│    image_upload_record              │
│  (图片上传记录表)                    │
└─────────────────────────────────────┘
```

## 5. 级联删除规则

| 被删除表 | 影响范围 |
|----------|----------|
| student_profile | 级联删除 student_user_mapping、student_open_subjects、image_upload_record |

## 6. 并发控制

使用 `ConcurrencyCheck` 特性在 updated_at 字段上实现乐观并发控制：
- 更新时检查 updated_at 是否被其他事务修改
- 如果被修改，抛出 DbUpdateConcurrencyException
- 客户端需要重新获取最新数据并重试
