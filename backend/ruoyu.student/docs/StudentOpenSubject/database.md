# 学生开放科目 - 数据库设计文档

## 1. 概述

学生开放科目模块负责管理学生可以学习的科目范围，包括科目的开放时间等配置。

## 2. 数据表设计

### 2.1 student_open_subjects（学生开放科目表）

存储学生的科目开放配置。

| 字段名 | 类型 | 约束 | 说明 |
|--------|------|------|------|
| id | UUID | PRIMARY KEY | 唯一标识符 |
| student_id | UUID | NOT NULL, FK | 学生唯一标识 |
| subject | INT | NOT NULL | 学科编号（1-9） |
| open_start_date | DATE | NOT NULL | 开放开始日期 |
| open_end_date | DATE | NULLABLE | 开放结束日期，NULL表示永久有效 |
| created_at | TIMESTAMP | NOT NULL | 创建时间 |
| updated_at | TIMESTAMP | NOT NULL | 更新时间 |

**索引设计：**
- `pk_student_open_subjects` ON (student_id, subject) UNIQUE
- `idx_student_open_subjects_date_range` ON (student_id, open_start_date, open_end_date)

**外键约束：**
- student_id -> student_profile(id)，级联删除

## 3. Subject 枚举

| 值 | 枚举 | 说明 |
|----|------|------|
| 0 | SUBJECT_UNSPECIFIED | 未指定 |
| 1 | CHINESE | 语文 |
| 2 | MATHEMATICS | 数学 |
| 3 | ENGLISH | 英语 |
| 4 | PHYSICS | 物理 |
| 5 | CHEMISTRY | 化学 |
| 6 | BIOLOGY | 生物 |
| 7 | HISTORY | 历史 |
| 8 | GEOGRAPHY | 地理 |
| 9 | POLITICS | 政治 |

## 4. 设计说明

### 4.1 唯一性约束

- student_id + subject 组合唯一
- 每个学生同一科目只能配置一次

### 4.2 有效期控制

- open_start_date：科目开放的起始日期
- open_end_date：科目开放的结束日期，NULL表示永久有效
- 查询时需要检查当前日期是否在有效期内

### 4.3 逻辑删除

- 不使用物理删除，通过设置 open_end_date 实现软控制
- 查询活跃科目时，过滤 open_end_date < 当前日期的记录

## 5. ER 图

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
│    student_open_subjects            │
│  (学生开放科目表)                    │
│                                     │
│  • id (PK)                         │
│  • student_id (FK)                  │
│  • subject                         │
│  • open_start_date                  │
│  • open_end_date                    │
│  • created_at                       │
│  • updated_at                       │
└─────────────────────────────────────┘
```

## 6. 级联删除

删除 student_profile 时，级联删除所有关联的 student_open_subjects 记录。

## 7. 查询示例

### 7.1 查询学生的所有科目

```sql
SELECT * FROM student_open_subjects
WHERE student_id = @studentId
  AND open_start_date <= CURRENT_DATE
  AND (open_end_date IS NULL OR open_end_date >= CURRENT_DATE);
```

### 7.2 查询学生的活跃科目

```sql
SELECT * FROM student_open_subjects
WHERE student_id = @studentId
  AND CURRENT_DATE BETWEEN open_start_date AND COALESCE(open_end_date, '9999-12-31');
```
