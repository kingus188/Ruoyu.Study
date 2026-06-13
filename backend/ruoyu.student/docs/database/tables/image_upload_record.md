# image_upload_record — 图片上传记录表

## 基本信息

- 表名：`image_upload_record`
- 所属数据库：`ruoyu_study_student`
- 实体类：`ImageUploadRecordEntity`

## 字段定义

| 字段 | 类型 | 约束 | 说明 |
|------|------|------|------|
| id | UUID | 主键 | 唯一标识符，自动生成 |
| student_id | VARCHAR(36) | NOT NULL | 学生引用（逻辑引用，无外键） |
| status | INT | NOT NULL | 状态：1=Pending, 2=Processing, 3=UnderReview, 4=Failed, 5=Returned |
| image_paths | TEXT | NOT NULL, DEFAULT '[]' | 图片 OSS 路径，JSON 数组（建议不超过 9 张，为 VL 分析能力边界） |
| image_rotations | TEXT | DEFAULT '[]' | 图片旋转角度，JSON 数组 |
| comments | TEXT | | 用户备注 |
| version | INT | NOT NULL, DEFAULT 0 | 乐观锁版本号（IsConcurrencyToken） |
| created_at | TIMESTAMPTZ | NOT NULL | 记录创建时间 |
| updated_at | TIMESTAMPTZ | | 最后更新时间 |

## 索引

| 索引名 | 字段 | 类型 | 说明 |
|--------|------|------|------|
| idx_image_upload_record_student_id | student_id | B-tree | 按学生查询上传记录 |
| idx_image_upload_record_student_id_status | (student_id, status) | B-tree | 按学生和状态筛选 |
| idx_image_upload_record_status_created_at | (status, created_at) | B-tree | 按状态和时间查询（清理/监控） |

## 约束

- 主键：`id`
- 并发控制：`version` 使用 IsConcurrencyToken

## 重要设计说明

- 本表是**纯图片容器**，不携带 subject / grade / classification 字段
- 一次上传建议不超过 9 张图片（VL 分析能力边界，服务端不做硬性数量限制）
- `image_paths` 数组索引即为"原始索引"，下游 mistake_item 的 source_regions 引用此索引
- `image_paths` 是否为空是判断"上传记录是否处理完毕"的业务层信号（非数据库约束，由 `DeleteUploadRecordAfterReviewAsync` 在业务层检查）
- 一条上传记录可对应 0..N 条 mistake_item（通过 mistake_item.source_upload_id）
- **UnderReview 状态锁定**：当 status=3 (UnderReview) 时，学生端操作（删除记录、移除图片、追加图片）被阻止，防止学生修改正在被教师审核的记录。UnderReview 语义为"审核中"，即 Assign 后标记，图片已分配给 MistakeItem

## 被引用关系

- `image_fingerprint.upload_record_id` → 本表 `id`（CASCADE DELETE）
