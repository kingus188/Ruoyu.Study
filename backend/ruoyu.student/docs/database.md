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
    image_paths             JSONB NOT NULL,            -- 图片路径，JSON数组
    image_rotations         JSONB,                     -- 图片旋转角度，JSON数组
    comments                TEXT,                      -- 用户备注
    created_at              TIMESTAMP WITH TIME ZONE NOT NULL,
    updated_at              TIMESTAMP WITH TIME ZONE NOT NULL
)
```

**注意**：`subject`、`grade`、`classification` 三个字段已从此表移除。这些属性由下游业务实体（`mistake_item`、`homework_item`）携带，上传记录本身作为"图片容器"不承担分类职责。通过 `image_paths` 是否为空来判断上传记录是否处理完毕。详见 [database-spec.md](../../../docs/database-spec.md) 中的"数据模型变更"章节。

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
```

## 实体关系

- 一个学生档案可以有多个用户关联（通过 student_user_mapping 表实现多对多）
- 一个学生档案可以有多个打卡记录（一对多）
- 一个打卡记录包含多个打卡项目（一对多，级联删除）
- 一个学生档案可以有多条图片上传记录（一对多）
- 一条上传记录可以关联多个错题条目（通过 mistake_item.source_upload_id）
