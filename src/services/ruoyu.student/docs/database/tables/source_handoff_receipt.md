# source_handoff_receipt — 原消费历史回执

Student主责原提交证明，协议见[SourceHandoff](../../Integration/Mistake/SourceHandoff.md)。

| 字段 / 约束 | 事实 |
|---|---|
| receipt_id UUID PK | 非零服务端身份 |
| snapshot_id UUID UNIQUE NOT NULL | RESTRICT FK upload_source_snapshot(snapshot_id)，原snapshot永久 |
| source_upload_id/content_revision UUID UNIQUE组合、operation_id TEXT UNIQUE | 原来源身份和固定mistake-handoff操作 |
| student_id/groups_digest TEXT | 原学生、受信封口集合声明 |
| payload_canonical/payload_digest/targets TEXT、target_keys TEXT[] | 完整source-handoff-v1身份、固定map与永久exact-key refs |
| committed_at TIMESTAMPTZ | 数据库UTC原提交时间 |
| record_deleted BOOLEAN、remaining_image_count INTEGER | 原精确投影结果 |
| resulting_content_revision UUID nullable | 剩余非空时新GUID，原record删除时NULL |

同source/revision、snapshot/op只一份。INSERT guard绑定原snapshot/current/完整目标/编码；deferred result guard要求同事务消费全部精确mistake位置，剩余非空一次补最终revision或全空墓碑+DELETE。不允许部分COMMIT、原receipt更新/删除/TRUNCATE。结果revision补全仅接受此前NULL且原其他字段不变，未补全行不能提交。

快照不再FK到当前record；archive保留snapshot/源键/固定targets永久pins，当前合法编辑/删除不改变原receipt。历史查询验证原snapshot/canonical/targets/结果，DB坏数据失败关闭。SQL函数不证明S3字节或DB账号服务身份。

AddSourceHandoffReceipt正规迁移/EF snapshot/初始化双轨幂等，启动覆盖原active/archived freeze guards；非空Down拒绝。完整dump/restore包括两表、当前record/fingerprint/tombstone和所有guards，保留对象桶。见[迁移](../migrations.md)。
