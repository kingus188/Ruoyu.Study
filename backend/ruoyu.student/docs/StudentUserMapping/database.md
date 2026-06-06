# 学生用户映射 - 数据库设计文档

## 1. 概述

学生用户映射模块负责管理学生与平台用户之间的多对多归属关系。一个学生可以关联多个用户，一个用户也可以关联多个学生。

## 2. 数据表设计

### 2.1 student_user_mapping（学生用户映射表）

存储学生与平台用户的关联关系。

| 字段名 | 类型 | 约束 | 说明 |
|--------|------|------|------|
| student_id | UUID | PRIMARY KEY (Part 1), FK | 学生唯一标识 |
| user_id | VARCHAR(36) | PRIMARY KEY (Part 2) | 平台用户ID |
| is_default | BOOLEAN | NOT NULL | 是否为默认学生 |

**索引设计：**
- `pk_student_user_mapping` ON (student_id, user_id) PRIMARY KEY
- `idx_student_user_mapping_user_id` ON (user_id)

**外键约束：**
- student_id -> student_profile(id)，级联删除

## 3. 设计说明

### 3.1 多对多关系

- 一个学生可以关联多个用户（多账号登录）
- 一个用户可以关联多个学生（家长关联多个孩子）
- student_id + user_id 组合唯一

### 3.2 默认学生

- is_default 字段标识用户登录时的默认学生
- 每个用户的多个学生中，只能有一个 is_default = true
- 首次关联时自动设置为默认学生

## 4. ER 图

```
┌─────────────────────────────────────┐
│     student_profile                 │
│  (学生档案表)                       │
│                                     │
│  • id (PK)                         │
│  • name                            │
│  • grade                           │
└───────┬─────────────────────────────┘
        │ 1:N
        ▼
┌─────────────────────────────────────┐
│    student_user_mapping              │
│  (学生用户映射表)                    │
│                                     │
│  • student_id (PK, FK)              │
│  • user_id (PK)                    │
│  • is_default                       │
└─────────────────────────────────────┘
```

## 5. 业务规则

### 5.1 创建映射

- student_id 必须存在
- user_id 不能为空
- 同一 (student_id, user_id) 组合不能重复

### 5.2 删除映射

- 删除前检查学生是否还有其他用户关联
- 至少保留一个用户关联（防止孤儿记录）

### 5.3 设置默认学生

- 每个用户只能有一个默认学生
- 设置新默认学生时，自动取消旧的默认学生

## 6. 级联删除

删除 student_profile 时，级联删除所有关联的 student_user_mapping 记录。
