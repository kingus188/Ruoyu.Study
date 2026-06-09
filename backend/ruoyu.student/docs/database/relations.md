# 实体关系

## 关系图

```text
student_profile
├── 1:N → student_user_mapping (student_id, CASCADE DELETE)
├── 1:N → student_open_subjects (student_id, CASCADE DELETE)
└── 1:N → image_upload_record (student_id, 逻辑引用无外键)
              └── 1:N → image_fingerprint (upload_record_id, CASCADE DELETE)

image_upload_record ──(逻辑引用)──→ mistake_item (source_upload_id, 无外键)
```

## 关系明细

| 主表 | 从表 | 外键字段 | 删除策略 | 说明 |
|------|------|----------|----------|------|
| student_profile | student_user_mapping | student_id | CASCADE | 删除学生时级联删除映射 |
| student_profile | student_open_subjects | student_id | CASCADE | 删除学生时级联删除开放学科 |
| student_profile | image_upload_record | student_id | 无外键 | 逻辑引用，需业务层处理 |
| image_upload_record | image_fingerprint | upload_record_id | CASCADE | 删除记录时级联删除指纹 |
| image_upload_record | mistake_item | source_upload_id | 无外键 | 跨服务引用，由 mistake 侧维护 |

## 跨服务引用

- `student_user_mapping.user_id` 引用 `QuantumZhou.Identity` 的账户 ID，无外键约束
- `image_upload_record` 通过 `mistake_item.source_upload_id` 被 mistake 服务引用，无外键约束
