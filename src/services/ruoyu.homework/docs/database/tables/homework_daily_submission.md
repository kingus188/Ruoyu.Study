# homework_daily_submission

## 表名

`homework_daily_submission`

## 用途

PeriodicCheckIn 类型的日历子表，每天一条记录，存储学生每日打卡提交。

## DDL

```sql
CREATE TABLE IF NOT EXISTS homework_daily_submission (
    id            UUID NOT NULL,
    homework_id   UUID NOT NULL,
    student_id    UUID NOT NULL,
    sub_date      DATE NOT NULL,
    image_paths   JSONB NOT NULL DEFAULT '[]',
    status        VARCHAR(20) NOT NULL DEFAULT 'submitted',
    score         REAL NULL,
    penalty       REAL NOT NULL DEFAULT 0,
    submitted_at  TIMESTAMPTZ NULL,
    reviewed_by   UUID NULL,
    reviewed_at   TIMESTAMPTZ NULL,
    created_at    TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT PK_homework_daily_submission PRIMARY KEY (id),
    CONSTRAINT FK_homework_daily_submission_homework
        FOREIGN KEY (homework_id) REFERENCES homework(id) ON DELETE CASCADE,
    CONSTRAINT UQ_hds_homework_student_date
        UNIQUE (homework_id, student_id, sub_date)
);

CREATE INDEX IF NOT EXISTS idx_hds_calendar
    ON homework_daily_submission (homework_id, student_id, sub_date);
```

## 字段说明

| 列名 | 类型 | 约束 | 说明 |
|------|------|------|------|
| `id` | UUID | PK | 主键 |
| `homework_id` | UUID | NOT NULL, FK → homework(id) CASCADE | 关联作业 ID |
| `student_id` | UUID | NOT NULL | 学生 ID |
| `sub_date` | DATE | NOT NULL | 提交日期（UTC 日期） |
| `image_paths` | JSONB | NOT NULL DEFAULT '[]' | 图片路径 JSON 数组 |
| `status` | VARCHAR(20) | NOT NULL DEFAULT 'submitted' | 提交状态：submitted / late / reviewed |
| `score` | REAL | NULL | 当日得分（教师评分） |
| `penalty` | REAL | NOT NULL DEFAULT 0 | 当日罚分 |
| `submitted_at` | TIMESTAMPTZ | NULL | 提交时间戳 |
| `reviewed_by` | UUID | NULL | 评审教师 ID |
| `reviewed_at` | TIMESTAMPTZ | NULL | 评审时间戳 |
| `created_at` | TIMESTAMPTZ | NOT NULL DEFAULT now() | 创建时间 |

## 约束

- **UNIQUE(homework_id, student_id, sub_date)**：保证每天每个学生在同一作业下只有一条记录（幂等 upsert 依据）。

## 索引

| 索引名 | 列 | 用途 |
|--------|-----|------|
| `idx_hds_calendar` | `homework_id, student_id, sub_date` | 日历视图聚合查询 |

## penalty 规则

| 场景 | penalty | status |
|------|---------|--------|
| 窗口内缺勤（未提交） | +1.0 | — |
| 超期提交（sub_date > start_date + window_days） | +0.5 | `late` |
| 全勤（actual_days == period_days 且全部按时） | bonus +5 | — |

## 评分模型（scoring_model = completion_rate）

```
final_score = (actual_days / period_days) × 60
            + avg(daily_score) × 30
            - SUM(penalty)
            + (actual_days == period_days AND all_on_time ? +5 : 0)
```

- `actual_days`：实际提交天数
- `daily_score`：教师对每日提交的评分（未评为 0）
- 教师可手动覆盖 final_score
