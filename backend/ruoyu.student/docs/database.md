# 学生学习服务数据库设计

## 单库设计 (ruoyu_study_student)

所有学生相关的数据存储在单一 PostgreSQL 数据库中。

```sql
-- student_profile 学生档案表
student_profile (
    id              UUID PRIMARY KEY,
    name            VARCHAR(100) NOT NULL,          -- 创建索引 idx_student_profile_name
    grade           INT NOT NULL,
    created_at      TIMESTAMP WITH TIME ZONE NOT NULL,
    updated_at      TIMESTAMP WITH TIME ZONE NOT NULL  -- 并发控制 (RowVersion)
)

-- student_user_mapping 学生用户关联表
student_user_mapping (
    student_id      UUID NOT NULL REFERENCES student_profile(id) ON DELETE CASCADE,
    user_id         VARCHAR(36) NOT NULL
)

-- check_in 打卡记录表
check_in (
    id              UUID PRIMARY KEY,
    student_id      VARCHAR(36) NOT NULL,
    date            VARCHAR(10) NOT NULL,     -- 打卡日期 (yyyy-MM-dd)
    is_completed    BOOLEAN NOT NULL,
    created_at      TIMESTAMP WITH TIME ZONE NOT NULL
)

-- check_in_item 打卡项目表
check_in_item (
    id              UUID PRIMARY KEY,
    check_in_id     UUID NOT NULL REFERENCES check_in(id) ON DELETE CASCADE,
    type            INT NOT NULL,             -- 项目类型 (0=单词拼写, 1=中文意思, 2=原文背诵)
    is_completed    BOOLEAN NOT NULL,
    completed_at    TIMESTAMP WITH TIME ZONE  -- 完成时间戳
)

-- image_upload_record 图片上传记录表
image_upload_record (
    id                      UUID PRIMARY KEY,
    student_id              VARCHAR(36) NOT NULL,
    status                  INT NOT NULL,             -- 状态：1=Pending, 2=Processing, 3=Completed, 4=Failed, 5=Returned
    image_paths             JSONB NOT NULL,            -- 图片路径，JSON数组(最多 9 张)
    image_rotations         JSONB,                     -- 图片旋转角度，JSON数组
    comments                TEXT,                      -- 用户备注
    created_at              TIMESTAMP WITH TIME ZONE NOT NULL,
    updated_at              TIMESTAMP WITH TIME ZONE NOT NULL
)

-- image_fingerprint 图片指纹表
image_fingerprint (
    id                  UUID PRIMARY KEY,
    hash                VARCHAR(64) NOT NULL,         -- SHA256 哈希
    student_id          VARCHAR(36) NOT NULL,
    upload_record_id    UUID NOT NULL REFERENCES image_upload_record(id) ON DELETE CASCADE,
    image_index         INT NOT NULL,                 -- 图片在 upload_record 中的原始索引
    oss_path            TEXT NOT NULL,
    created_at          TIMESTAMP WITH TIME ZONE NOT NULL
)
```

## 重要设计说明

### image_upload_record 是纯图片容器

`subject`、`grade`、`classification` 三个字段**已从 `image_upload_record` 表移除**。这些属性由下游业务实体（`mistake_item`）携带，上传记录本身作为"图片容器"不承担分类职责。通过 `image_paths` 是否为空数组来判断上传记录是否处理完毕。

### 一次最多 9 张图片

`UploadImagesByPaths` / `UploadImages` 接口在服务端强校验 `staging_paths.Count ≤ 9`。`image_paths` 数组的索引顺序即为上传时的"原始索引"，下游 mistake_item 的 `source_regions` 引用图片时使用此原始索引。

### 空记录自动删除

当 `image_paths` 数组被清空时（即 `RemoveImagesFromRecord` 移除了最后一张图片），整条 `image_upload_record` 记录**自动删除**（连带删除全部 `image_fingerprint` 记录和 OSS 文件）。详见 [database-spec.md](../../../docs/database-spec.md) 中的"数据模型变更"章节。

### 与 mistake_item 的关系

一条 `image_upload_record` 可对应 0..N 条 `mistake_item`（通过 `mistake_item.source_upload_id` 关联）。多个 mistake_item 可共享同一 `source_upload_id`，实现"一次上传多张图片 → 拆分到多道错题"。

## 索引与约束

```sql
-- student_profile 索引
CREATE INDEX idx_student_profile_name ON student_profile(name);

-- student_user_mapping 约束与索引
ALTER TABLE student_user_mapping ADD CONSTRAINT pk_student_user_mapping PRIMARY KEY (student_id, user_id);
CREATE INDEX idx_student_user_mapping_user_id ON student_user_mapping(user_id);

-- check_in 约束与索引
ALTER TABLE check_in ADD CONSTRAINT uq_check_in_student_date UNIQUE (student_id, date);
CREATE INDEX idx_check_in_student_date ON check_in(student_id, date);

-- check_in_item 索引
CREATE INDEX idx_check_in_item_check_in_id ON check_in_item(check_in_id);

-- image_upload_record 索引
CREATE INDEX idx_image_upload_record_student_id ON image_upload_record(student_id);
CREATE INDEX idx_image_upload_record_status ON image_upload_record(status);

-- image_fingerprint 约束与索引
ALTER TABLE image_fingerprint ADD CONSTRAINT uq_image_fingerprint_student_hash UNIQUE (student_id, hash);
CREATE INDEX idx_image_fingerprint_upload_record_id ON image_fingerprint(upload_record_id);
CREATE INDEX idx_image_fingerprint_student_id ON image_fingerprint(student_id);
```

## 实体关系

- 一个学生档案可以有多个用户关联（通过 student_user_mapping 表实现多对多）
- 一个学生档案可以有多个打卡记录（一对多）
- 一个打卡记录包含多个打卡项目（一对多，级联删除）
- 一个学生档案可以有多条图片上传记录（一对多）
- 一条上传记录关联多个指纹记录（一对多，级联删除）
- 一条上传记录可对应 0..N 条 `mistake_item`（通过 `mistake_item.source_upload_id`，无外键约束）
