# 图片上传管理 - 数据库设计文档

## 1. 概述

图片上传管理模块负责管理学生上传的错题图片，包括上传记录、图片指纹等功能。

## 2. 数据表设计

### 2.1 image_upload_record（图片上传记录表）

存储学生上传图片的记录信息。

| 字段名 | 类型 | 约束 | 说明 |
|--------|------|------|------|
| id | UUID | PRIMARY KEY | 唯一标识符 |
| student_id | VARCHAR(36) | NOT NULL | 学生唯一标识 |
| status | INT | NOT NULL | 状态：1=Pending, 2=Processing, 3=Completed, 4=Failed, 5=Returned |
| image_paths | TEXT | NOT NULL | JSON数组，存储OSS图片路径列表（最多9张） |
| image_rotations | TEXT | NOT NULL | JSON数组，存储每张图片的旋转角度（0, 90, 180, 270） |
| comments | TEXT | NULLABLE | 用户备注 |
| created_at | TIMESTAMP | NOT NULL | 创建时间 |
| updated_at | TIMESTAMP | NULLABLE | 更新时间（并发控制） |
| version | INT | NOT NULL | 乐观锁版本号 |

**索引设计：**
- `idx_image_upload_record_student_id` ON (student_id)
- `idx_image_upload_record_student_status` ON (student_id, status)
- `idx_image_upload_record_status_created` ON (status, created_at)

**设计说明：**
- image_paths 使用 JSONB 数组存储，支持最多 9 张图片
- image_rotations 与 image_paths 索引对应，记录每张图片的旋转角度
- status 字段控制记录的处理流程
- version 字段用于乐观并发控制

### 2.2 image_fingerprint（图片指纹表）

存储图片的唯一指纹，用于防止重复上传和图片去重。

| 字段名 | 类型 | 约束 | 说明 |
|--------|------|------|------|
| id | UUID | PRIMARY KEY | 唯一标识符 |
| hash | VARCHAR(64) | NOT NULL | 图片SHA256哈希值 |
| student_id | VARCHAR(36) | NOT NULL | 学生唯一标识 |
| upload_record_id | UUID | NOT NULL, FK | 关联的上传记录ID |
| image_index | INT | NOT NULL | 图片在上传记录中的原始索引 |
| oss_path | TEXT | NOT NULL | OSS存储路径 |
| created_at | TIMESTAMP | NOT NULL | 创建时间 |

**索引设计：**
- `idx_image_fingerprint_hash_student` ON (hash, student_id) UNIQUE
- `idx_image_fingerprint_upload_record` ON (upload_record_id)

**外键约束：**
- upload_record_id -> image_upload_record(id)，级联删除

**设计说明：**
- hash + student_id 唯一约束，防止同一学生重复上传相同图片
- upload_record_id 建立与上传记录的关联，支持级联删除
- image_index 记录图片在原始上传记录中的位置

## 3. 状态枚举

### 3.1 UploadStatus（上传记录状态）

| 值 | 枚举 | 说明 |
|----|------|------|
| 1 | PENDING | 待处理 |
| 2 | PROCESSING | 处理中 |
| 3 | COMPLETED | 已完成 |
| 4 | FAILED | 处理失败 |
| 5 | RETURNED | 已退回 |

### 3.2 OssBucket（OSS存储桶）

| 值 | 枚举 | 说明 |
|----|------|------|
| 1 | MISTAKES | 错题桶 |
| 2 | UPLOADS | 上传桶 |
| 3 | QUESTIONS | 题目桶 |

## 4. ER 图

```
┌─────────────────────────────────────┐
│     student_profile                 │
│  (学生档案表)                       │
└───────────────┬─────────────────────┘
                │ 1:N
                ▼
┌─────────────────────────────────────┐
│    image_upload_record              │
│  (图片上传记录表)                    │
│                                     │
│  • id (PK)                         │
│  • student_id (FK)                 │
│  • status                          │
│  • image_paths (JSON)               │
│  • image_rotations (JSON)           │
└───────────────┬─────────────────────┘
                │ 1:N
                ▼
┌─────────────────────────────────────┐
│    image_fingerprint                │
│  (图片指纹表)                       │
│                                     │
│  • id (PK)                         │
│  • hash                            │
│  • student_id                       │
│  • upload_record_id (FK)            │
│  • image_index                      │
│  • oss_path                         │
└─────────────────────────────────────┘
```

## 5. 数据流转

```
创建上传记录 → status=1 (PENDING)
      ↓
  入队分析 → status=2 (PROCESSING)
      ↓
┌─────────────────────────────────────┐
│         VL 分析处理                   │
│                                     │
│  成功 → 创建错题 → status=3 (COMPLETED)
│  失败 → status=4 (FAILED)          │
│  退回 → status=5 (RETURNED)         │
└─────────────────────────────────────┘
```

## 6. 级联删除

- 删除 image_upload_record 时，级联删除关联的 image_fingerprint
- 删除 student_profile 时，级联删除关联的 image_upload_record 和 image_fingerprint
