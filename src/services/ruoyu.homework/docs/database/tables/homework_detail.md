# homework_detail

## 当前扩展字段（2026-08）

| 列名 | 类型 | 说明 |
|------|------|------|
| `assignment_instructions` | TEXT NULL | Normal 作业详情及要求的兼容镜像；共同字段位于 `homework.assignment_instructions` |
| `submission_comments` | TEXT NULL | 学生提交备注 |
| `submitted_at` | TIMESTAMPTZ NULL | 学生提交时间 |
| `score` | INT NULL | 教师评分，范围 0–100 |
| `review_comments` | TEXT NULL | 教师评语 |
| `reviewed_by` | UUID NULL | 批阅教师 ID |
| `reviewed_at` | TIMESTAMPTZ NULL | 批阅时间 |

`comments` 仅作为历史兼容列保留。新建 Normal 会把详情及要求同时写入 `homework.assignment_instructions` 和本表兼容镜像；读取历史 Normal 时会回退到本字段。服务启动时通过幂等 DDL 为存量数据库补列。

## 表名

`homework_detail`

## 用途

Normal 类型作业的详情子表，存储图片路径和教师评语。仅 Normal 类型使用。

## DDL

```sql
CREATE TABLE IF NOT EXISTS homework_detail (
    id          UUID NOT NULL,
    homework_id UUID NOT NULL,
    image_paths TEXT NOT NULL DEFAULT '[]',
    comments    TEXT NULL,
    CONSTRAINT PK_homework_detail PRIMARY KEY (id),
    CONSTRAINT FK_homework_detail_homework_homework_id
        FOREIGN KEY (homework_id) REFERENCES homework(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS IX_homework_detail_homework_id ON homework_detail (homework_id);
```

## 字段说明

| 列名 | 类型 | 约束 | 说明 |
|------|------|------|------|
| `id` | UUID | PK | 主键 |
| `homework_id` | UUID | NOT NULL, FK → homework(id) CASCADE | 关联作业 ID |
| `image_paths` | TEXT (JSONB) | NOT NULL DEFAULT '[]' | 图片路径 JSON 数组 |
| `comments` | TEXT | NULL | 教师评语 |

## 关系

- `homework_detail.homework_id` → `homework.id`（CASCADE DELETE）
- 与 `homework` 为 1:1 关系（Normal 类型）
