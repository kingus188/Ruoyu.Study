# 学生开放科目查询 - 需求文档

## 1. 概述

查询指定学生的开放科目列表，供学生端和管理端使用。

## 2. 功能需求

### 2.1 获取学生开放科目

查询指定学生的开放科目列表。

| 项目 | 说明 |
|------|------|
| **输入** | 学生ID、是否仅查询生效中的科目 |
| **输出** | 科目列表（包含科目ID、开放时间、生效状态） |
| **业务规则** | - active_only=true 时仅返回当前时间在开放时间范围内的科目 <br> - 按科目编号排序 |

### 2.2 数据库支持

使用 student_open_subjects 表，索引：
- `pk_student_open_subjects` ON (student_id, subject) UNIQUE
- `idx_student_open_subjects_date_range` ON (student_id, open_start_date, open_end_date)

## 3. 查询示例

```sql
SELECT * FROM student_open_subjects
WHERE student_id = @studentId
  AND open_start_date <= CURRENT_DATE
  AND (open_end_date IS NULL OR open_end_date >= CURRENT_DATE);
```

## 4. 非功能需求

- 查询操作 P95 < 100ms
