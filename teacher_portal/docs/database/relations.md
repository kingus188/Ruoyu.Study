# 实体关系图

## ER 图

```
+-------------------+         +-------------------+
|  teacher_accounts |         |  teacher_subjects |
+-------------------+         +-------------------+
| id (PK)           |<--------| id (PK)           |
| user_id (UK)      | 1     N | teacher_id (FK)   |
| phone (UK)        |         | subject           |
| username          |         | created_at        |
| created_at        |         +-------------------+
| updated_at        |
+-------------------+
```

## 关系说明

| 从 | 到 | 关系类型 | 外键 | 删除行为 |
|----|----|----------|------|----------|
| teacher_accounts | teacher_subjects | 一对多 | teacher_subjects.teacher_id → teacher_accounts.id | CASCADE |
