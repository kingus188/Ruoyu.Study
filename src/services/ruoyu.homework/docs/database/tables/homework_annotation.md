# homework_annotation

每张一次性作业原图对应一条批注主记录。`source_image_path` 必须来自 `homework_detail.image_paths`，原图引用不可被批改流程覆盖。

| 列 | 类型 | 说明 |
|---|---|---|
| `id` | UUID PK | 批注 ID |
| `homework_id` | UUID FK | 一次性作业 ID，级联删除 |
| `source_image_path` | TEXT | 学生原图路径；与 homework_id 唯一 |
| `current_revision_id` | UUID NULL | 当前展示版本 ID |
| `current_revision_number` | INT | 乐观并发版本号 |
| `created_at` / `updated_at` | TIMESTAMPTZ | 创建与更新时间 |

当前版本指针不删除历史 Revision。学生原图仍由 `homework_detail.image_paths` 主责。
