# homework

## 表名

`homework`

## 用途

作业主表，支持 Normal（一次性作业）和 PeriodicCheckIn（周期性打卡）两种类型。

## DDL

```sql
CREATE TABLE IF NOT EXISTS homework (
    id              UUID NOT NULL,
    student_id      VARCHAR(36) NOT NULL,
    subject         INT NOT NULL,
    grade           INT NOT NULL,
    title           VARCHAR(200) NULL,
    status          INT NOT NULL,
    deadline        TIMESTAMPTZ NULL,
    created_at      TIMESTAMPTZ NOT NULL,
    updated_at      TIMESTAMPTZ NULL,
    homework_type   VARCHAR(30) NOT NULL DEFAULT 'Normal',
    period_mode     VARCHAR(30) NULL,
    period_days     INT NULL,
    window_days     INT NULL,
    start_date      DATE NULL,
    scoring_model   VARCHAR(30) NOT NULL DEFAULT 'completion_rate',
    teacher_id      UUID NULL,
    CONSTRAINT PK_homework PRIMARY KEY (id)
);

CREATE INDEX IF NOT EXISTS IX_homework_student_id ON homework (student_id);
CREATE INDEX IF NOT EXISTS IX_homework_student_id_subject_grade_status ON homework (student_id, subject, grade, status);
CREATE INDEX IF NOT EXISTS IX_homework_status ON homework (status);
CREATE INDEX IF NOT EXISTS IX_homework_created_at ON homework (created_at);
CREATE INDEX IF NOT EXISTS IX_homework_homework_type ON homework (homework_type);
CREATE INDEX IF NOT EXISTS IX_homework_teacher_id ON homework (teacher_id);
```

## 字段说明

| 列名 | 类型 | 约束 | 说明 |
|------|------|------|------|
| `id` | UUID | PK | 主键 |
| `student_id` | VARCHAR(36) | NOT NULL | 学生 ID |
| `subject` | INT | NOT NULL | 学科代码（0-9） |
| `grade` | INT | NOT NULL | 年级代码（0-12） |
| `title` | VARCHAR(200) | NULL | 作业标题 |
| `status` | INT | NOT NULL | 状态：0=Unspecified, 1=Pending, 2=Submitted, 3=Reviewed |
| `deadline` | TIMESTAMPTZ | NULL | 截止时间（Normal 类型使用） |
| `created_at` | TIMESTAMPTZ | NOT NULL | 创建时间 |
| `updated_at` | TIMESTAMPTZ | NULL | 更新时间 |
| `homework_type` | VARCHAR(30) | NOT NULL DEFAULT 'Normal' | 作业类型：Normal / PeriodicCheckIn / PrintThenSubmit(reserved) |
| `period_mode` | VARCHAR(30) | NULL | 周期模式：consecutive_days / window_grace（仅 PeriodicCheckIn） |
| `period_days` | INT | NULL | 要求打卡天数（仅 PeriodicCheckIn） |
| `window_days` | INT | NULL | 窗口长度（>= period_days，容忍中断，仅 PeriodicCheckIn） |
| `start_date` | DATE | NULL | 打卡开始日期（仅 PeriodicCheckIn） |
| `scoring_model` | VARCHAR(30) | NOT NULL DEFAULT 'completion_rate' | 评分模型：completion_rate / daily_avg / manual(reserved) |
| `teacher_id` | UUID | NULL | 指派教师 ID（仅 PeriodicCheckIn） |

## 类型多态契约

| homework_type | 子存储 | 日常粒度 |
|---------------|--------|---------|
| Normal | homework_detail | 一次性 |
| PeriodicCheckIn | homework_daily_submission | 每天一行 |
| PrintThenSubmit | (reserved) | 每天 + print_job |

## 兼容性

- 历史 Normal 行：`homework_type` 默认 `'Normal'`，新列均为 NULL，不影响现有查询。
- `scoring_model` 默认 `'completion_rate'`，Normal 类型不读取此字段。

## 索引

| 索引名 | 列 | 用途 |
|--------|-----|------|
| `IX_homework_student_id` | `student_id` | 按学生查询 |
| `IX_homework_student_id_subject_grade_status` | `student_id, subject, grade, status` | 复合查询 |
| `IX_homework_status` | `status` | 按状态查询 |
| `IX_homework_created_at` | `created_at` | 按时间排序 |
| `IX_homework_homework_type` | `homework_type` | 按类型过滤 |
| `IX_homework_teacher_id` | `teacher_id` | 按教师查询 |
