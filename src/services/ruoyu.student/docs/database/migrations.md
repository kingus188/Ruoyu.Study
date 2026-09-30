# 迁移历史

## 迁移清单

| 迁移名称 | 日期 | 说明 |
|----------|------|------|
| InitialCreate | 2026-05-01 | 创建 student_profile, student_user_mapping, student_open_subjects 表 |
| AddIsDefaultToStudentUserMapping | 2026-05-01 | 为 student_user_mapping 添加 is_default 字段 |
| AddImageUploadTables | 2026-05-03 | 创建 image_upload_record, image_fingerprint 表 |
| AddCleanupIndexes | 2026-05-09 | 添加清理相关索引 |
| AddRecordTypeToUploadRecord | 2026-05-09 | 为上传记录添加 record_type 字段（后已移除） |
| AddSubjectGradeToUploadRecord | 2026-05-20 | 为上传记录添加学科和年级字段（后已移除） |
| AddImageRotationsToUploadRecord | 2026-05-22 | 为上传记录添加图片旋转信息 |
| RemoveCheckInTables | 2026-06-08 | 移除 check_in 和 check_in_item 表 |
| FingerprintSetNullOnDelete | 2026-06-28 | 将 image_fingerprint.upload_record_id 外键策略改为 ON DELETE SET NULL |
| AddReturnReasonToUploadRecord | 2026-06-28 | 为 image_upload_record 添加 return_reason 字段（可空），用于教师审核退回时记录退回原因 |
| AddProcessingScanFence | 2026-09-29 | 新增 `processing_entered_at`、数据库入态触发器及 `(status,created_at,id)` 扫描索引；现有 Processing 行以迁移时数据库时钟回填，既有上传数据不删除 |
| AddReturnedRecordOperation | 2026-09-30 | 新增 `returned_record_operation` 表（退回记录幂等操作，IKJEY4）：operation_id 主键、payload_digest 与 upload_record_id；`DatabaseInitializer.GetTableCreationSql` 同步双轨建表。纯新增表，无存量改写；回滚 = Mistake 停传 operationId，旧路径不受影响 |
| AddUploadRecordRemovalTombstone | 2026-09-30 | 新增 `upload_record_removal_tombstone` 表（上传记录删除墓碑，IKJEY6）：record_id 主键、removed_at、removed_image_count；`DatabaseInitializer.GetTableCreationSql` 同步双轨建表。纯新增表，无存量改写与回填；回滚 = 部署回退旧版本 |

`processing_entered_at` 由 PostgreSQL 触发器在 INSERT 为 Processing 或从其它状态转入 Processing 时写入，离开该状态时清空。扫描界限使用数据库时钟，不依赖应用节点时钟。迁移会锁定 `image_upload_record` 并为已有 Processing 行回填；部署前先停写、备份并评估锁等待。旧版本应用可忽略新增可空列，回退应用时保留列与触发器；若必须回退数据库结构，先停写与备份，再确认新扫描消费者已停用，不能在新消费者仍运行时执行 Down。

## 已移除的表

### check_in（已移除）

打卡记录表，于 2026-06-08 移除。打卡功能已从当前服务范围中移除。

### check_in_item（已移除）

打卡项目表，于 2026-06-08 移除。与 check_in 表一起级联删除。
