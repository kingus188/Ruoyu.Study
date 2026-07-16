# 命名与字段规范

## 数据库命名规范

- 表名：snake_case（如 `teacher_accounts`）
- 字段名：snake_case（如 `created_at`）
- 主键：`id`（UUID 或自增）
- 外键：`{table}_id`

## 通用字段规范

| 字段 | 类型 | 说明 |
|------|------|------|
| `created_at` | TIMESTAMPTZ | 创建时间 |
| `updated_at` | TIMESTAMPTZ | 更新时间 |
| `is_active` | BOOLEAN | 是否活跃 |
| `is_deleted` | BOOLEAN | 软删除标记 |
