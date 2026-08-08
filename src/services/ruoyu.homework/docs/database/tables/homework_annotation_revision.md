# homework_annotation_revision

批注的追加式版本历史。每次保存或回退都创建新行。

| 列 | 类型 | 说明 |
|---|---|---|
| `id` | UUID PK | Revision ID，同时参与受限 OSS 路径生成 |
| `annotation_id` | UUID FK | 批注主记录，级联删除 |
| `revision_number` | INT | 同一批注内单调递增并唯一 |
| `base_revision_id` | UUID NULL | 保存时的上一当前版本 |
| `document_json` | JSONB | 完整矢量文档；mark 包含 `id`、`batchId`、`createdAt` 和归一化坐标 |
| `rendered_image_path` | TEXT | 当前文档渲染后的 JPEG 路径 |
| `teacher_id` | UUID | 保存教师 |
| `change_kind` | VARCHAR(20) | `save`、`rollback`、`mark_revert`、`batch_revert`、`mark_restore` 或 `batch_restore` |
| `created_at` | TIMESTAMPTZ | 保存时间 |

整版回退 Revision 可复用目标版本的渲染图路径；选择性撤回或恢复会保存合并后的完整文档和新渲染图。引用审计保留全部历史版本对象。
