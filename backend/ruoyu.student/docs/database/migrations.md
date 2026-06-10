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

## 已移除的表

### check_in（已移除）

打卡记录表，于 2026-06-08 移除。打卡功能已从当前服务范围中移除。

### check_in_item（已移除）

打卡项目表，于 2026-06-08 移除。与 check_in 表一起级联删除。
