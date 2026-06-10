# image_fingerprint — 图片指纹表

## 基本信息

- 表名：`image_fingerprint`
- 所属数据库：`ruoyu_study_student`
- 实体类：`ImageFingerprintEntity`

## 字段定义

| 字段 | 类型 | 约束 | 说明 |
|------|------|------|------|
| id | UUID | 主键 | 唯一标识符，自动生成 |
| hash | VARCHAR(64) | NOT NULL | 图片 SHA256 哈希 |
| student_id | VARCHAR(36) | NOT NULL | 学生引用（逻辑引用，无外键） |
| upload_record_id | UUID | NOT NULL, 外键 | 上传记录 ID |
| image_index | INT | | 图片在上传记录中的原始索引 |
| oss_path | TEXT | NOT NULL | OSS 路径 |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |

## 索引

| 索引名 | 字段 | 类型 | 说明 |
|--------|------|------|------|
| idx_image_fingerprint_hash_student_id | (hash, student_id) | B-tree | 按哈希和学生查重 |
| idx_image_fingerprint_upload_record_id | upload_record_id | B-tree | 按上传记录查询指纹 |
| idx_image_fingerprint_oss_path | oss_path | B-tree | 按 OSS 路径查询（僵尸文件检测） |

## 约束

- 主键：`id`
- 外键：`upload_record_id` → `image_upload_record(id)` ON DELETE CASCADE

## 业务规则

- 同一学生的同一哈希只应存在一条指纹记录（**业务层保证**，非数据库约束；索引 `(hash, student_id)` 不含唯一约束）
- 上传记录删除时级联删除关联指纹
- OSS 路径用于僵尸文件检测（对比 ListOssObjects 和 GetRegisteredOssPaths）
