# upload_record_removal_tombstone — 上传记录删除墓碑表

## 基本信息

- 表名：`upload_record_removal_tombstone`
- 所属数据库：`ruoyu_study_student`
- 实体类：`UploadRecordRemovalTombstoneEntity`
- 引入迁移：`AddUploadRecordRemovalTombstone`（2026-09-30，IKJEY6）

## 字段定义

| 字段 | 类型 | 约束 | 说明 |
|------|------|------|------|
| record_id | UUID | 主键 | 被删除的 `image_upload_record.id`（逻辑引用，无外键） |
| removed_at | TIMESTAMPTZ | NOT NULL | 记录被 RemoveProcessedImages 删除的时间 |
| removed_image_count | INT | NOT NULL | 删除发生时记录中剩余并被移除的图片条数（分批移除时为最后一批的数量，非历史累计） |

## 索引

| 索引名 | 字段 | 类型 | 说明 |
|--------|------|------|------|
| PK_upload_record_removal_tombstone | record_id | B-tree（主键） | 每条被完整移除的记录至多一行墓碑 |

## 约束

- 主键：`record_id`

## 重要设计说明

- 只在 `RemoveProcessedImages` 使 `image_paths` 清空并删除记录的路径写入（部分移除不写）；与记录删除在同一 `SaveChanges` 中持久化。
- 三态语义（IKJEY6）：记录存在 → 现有移除逻辑（对已移除路径幂等无副作用）；记录不存在且墓碑存在 → `Success=true, RecordDeleted=true, RemainingImageCount=0`（重放成功）；记录不存在且无墓碑 → `Success=false, errorKind=unknown_record`（需上游核查，非可静默重试）。
- 存量边界：本表引入前已删除的记录没有墓碑，其重放按 `unknown_record` 返回；该历史对账缺口由 IKJ0IO 处理，不做数据回填。
- 回滚：纯新增表与响应字段，回滚 = 部署回退旧版本（旧行为 = 现状）；保留表无副作用。

## 被引用关系

- 无表引用本表；`record_id` 为对 `image_upload_record.id` 的逻辑引用（无外键）。
