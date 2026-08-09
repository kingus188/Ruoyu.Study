# homework_annotation_revision

批注的追加式版本历史。每次保存或回退都创建新行。

| 列 | 类型 | 说明 |
|---|---|---|
| `id` | UUID PK | Revision ID |
| `annotation_id` | UUID FK | 批注主记录，级联删除 |
| `revision_number` | INT | 同一批注内单调递增并唯一 |
| `base_revision_id` | UUID NULL | 保存时的上一当前版本 |
| `document_json` | JSONB | 完整矢量文档；mark 包含 `id`、`batchId`、`createdAt` 和归一化坐标 |
| `rendered_image_path` | TEXT NULL | 历史兼容的派生 JPEG 路径；新 Revision 为 NULL，不属于批注权威数据 |
| `teacher_id` | UUID | 保存教师 |
| `change_kind` | VARCHAR(20) | `save`、`rollback`、`mark_revert`、`batch_revert`、`mark_restore` 或 `batch_restore` |
| `created_at` | TIMESTAMPTZ | 保存时间 |

整版回退、选择性撤回和恢复都保存完整 JSON 文档且不生成图片。引用审计继续保留历史版本已有的派生对象，直至独立清理流程获批并执行。
