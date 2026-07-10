# homework_detail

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
