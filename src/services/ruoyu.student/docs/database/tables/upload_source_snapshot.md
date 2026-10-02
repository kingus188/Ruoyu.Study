# upload_source_snapshot — 显式来源快照

Student 主责持久取得的不可变来源；wire 与唯一语义模型见[来源快照](../../Integration/Mistake/SourceSnapshot.md)。

| 列 | 类型 / 约束 | 含义 |
|---|---|---|
| snapshot_id | UUID PRIMARY KEY | 服务端身份 |
| source_upload_id | UUID NOT NULL, FK image_upload_record(id) ON DELETE RESTRICT | 原来源仍保留，无级联 |
| content_revision | UUID NOT NULL | 条件匹配的当前来源身份 |
| manifest | TEXT NOT NULL | 完整独立 JSON 描述、原有有序 Path/Type/rotations、真实 length/SHA-256、学生和捕获主体/时间 |
| object_keys | TEXT[] NOT NULL | manifest 不同原键的精确引用，供受锁删除检查；不小写化 |
| acquired_at | TIMESTAMPTZ NOT NULL | 数据库捕获时钟 |
| acquired_by | TEXT NOT NULL | 已验证服务 subject |

唯一索引 `uq_upload_source_snapshot_source_revision(source_upload_id,content_revision)`。`trg_snapshot_immutable` 禁止任何 UPDATE/DELETE，`trg_snapshot_no_truncate` 禁止 TRUNCATE。来源 `trg_acquired_upload_source` 拒绝已取得行 DELETE 和 canonical content/student 改动，允许 metadata/status 和等价序列化。没有历史回填、TTL、释放或 tombstone 替代来源。

新增结构与 guard 在同一事务发布，正规 migration 与 stamped initializer 共用 `UploadSourceSnapshotSchema`；启动全流程以会话 advisory lock 串行化迁移发现/盖章/收敛。未知结构或无权限失败，不移除 guard 来修复。恢复必须同时包含本表、原来源和函数/触发器，非空时 schema Down 拒绝。见[迁移](../migrations.md)。
