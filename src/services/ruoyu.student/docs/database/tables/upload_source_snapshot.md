# upload_source_snapshot — 显式来源快照

Student 主责持久取得的不可变来源；wire 与唯一语义模型见[来源快照](../../Integration/Mistake/SourceSnapshot.md)。

| 列 | 类型 / 约束 | 含义 |
|---|---|---|
| snapshot_id | UUID PRIMARY KEY | 服务端身份 |
| source_upload_id | UUID NOT NULL，历史逻辑引用，无current FK | active时冻结，消费后当前可删除而历史仍保留 |
| content_revision | UUID NOT NULL | 条件匹配的当前来源身份 |
| manifest | TEXT NOT NULL | 完整独立 JSON 描述、原有有序 Path/Type/rotations、真实 length/SHA-256、学生和捕获主体/时间 |
| object_keys | TEXT[] NOT NULL | manifest 不同原键的精确引用，供受锁删除检查；不小写化 |
| acquired_at | TIMESTAMPTZ NOT NULL | 数据库捕获时钟 |
| acquired_by | TEXT NOT NULL | 已验证服务 subject |

唯一索引 `uq_upload_source_snapshot_source_revision(source_upload_id,content_revision)`。`trg_snapshot_immutable` 禁止任何 UPDATE/DELETE，`trg_snapshot_no_truncate` 禁止 TRUNCATE。来源 `trg_acquired_upload_source` 在无对应消费receipt时拒绝 DELETE/canonical content 改动；已消费允许current后续处理但历史student不变。所有snapshot仍永久pin，退休ID禁止复活；无TTL/物理释放。见[SourceHandoff](../../Integration/Mistake/SourceHandoff.md)。

新增结构与 guard 在同一事务发布，正规 migration 与 stamped initializer 共用 `UploadSourceSnapshotSchema`；启动全流程以会话 advisory lock 串行化迁移发现/盖章/收敛。未知结构或无权限失败，不移除 guard 来修复。恢复必须同时包含本表、原来源和函数/触发器，非空时 schema Down 拒绝。见[迁移](../migrations.md)。
