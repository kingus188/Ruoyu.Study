# teacher_subjects (教师科目表)

## 字段清单

| 字段名 | 类型 | 约束 | 默认值 | 说明 |
|--------|------|------|--------|------|
| id | BIGINT | PRIMARY KEY, AUTO INCREMENT | - | 主键 |
| teacher_id | BIGINT | NOT NULL, FOREIGN KEY | - | 教师账号ID，关联 teacher_accounts.id |
| subject | INT | NOT NULL | - | 科目代码（1-9） |
| created_at | TIMESTAMPTZ | NOT NULL | CURRENT_TIMESTAMP | 创建时间 |

## 索引

| 索引名 | 字段 | 类型 | 说明 |
|--------|------|------|------|
| IX_teacher_subjects_teacher_id_subject | teacher_id, subject | UNIQUE | 同一教师不能重复添加同一科目 |

## 外键关系

| 外键名 | 字段 | 引用表 | 引用字段 | 删除行为 |
|--------|------|--------|----------|----------|
| FK_teacher_subjects_teacher_accounts_teacher_id | teacher_id | teacher_accounts | id | CASCADE |

## 特殊说明

- subject 取值范围：1=语文, 2=数学, 3=英语, 4=物理, 5=化学, 6=生物, 7=历史, 8=地理, 9=政治
- 同一教师同一科目只能存在一条记录（联合唯一索引）
- 删除教师时级联删除所有科目记录
- 代码路径：backend/Database/Entity/TeacherSubject.cs, backend/Database/TeacherDbContext.cs
