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
    title           VARCHAR(200) NULL,
    assignment_instructions TEXT NULL,
    grading_type    VARCHAR(30) NULL,
    max_score       NUMERIC(10,2) NULL,
    status          INT NOT NULL,
    deadline        TIMESTAMPTZ NULL,
    created_at      TIMESTAMPTZ NOT NULL,
    updated_at      TIMESTAMPTZ NULL,
    homework_type   VARCHAR(30) NOT NULL DEFAULT 'Normal',
    period_days     INT NULL,
    start_date      DATE NULL,
    teacher_id      UUID NULL,
    batch_id        UUID NULL,
    CONSTRAINT PK_homework PRIMARY KEY (id)
);
-- 注意：batch_id 列和 IX_homework_batch_id 索引必须同时存在。
-- 初始化顺序：先确保列存在（ALTER TABLE ADD COLUMN），再确保索引存在（CREATE INDEX IF NOT EXISTS）。

CREATE INDEX IF NOT EXISTS IX_homework_student_id ON homework (student_id);
CREATE INDEX IF NOT EXISTS IX_homework_student_id_subject_status ON homework (student_id, subject, status);
CREATE INDEX IF NOT EXISTS IX_homework_status ON homework (status);
CREATE INDEX IF NOT EXISTS IX_homework_created_at ON homework (created_at);
CREATE INDEX IF NOT EXISTS IX_homework_homework_type ON homework (homework_type);
CREATE INDEX IF NOT EXISTS IX_homework_teacher_id ON homework (teacher_id);
CREATE INDEX IF NOT EXISTS IX_homework_batch_id ON homework (batch_id);
```

## 字段说明

| 列名 | 类型 | 约束 | 说明 |
|------|------|------|------|
| `id` | UUID | PK | 主键 |
| `student_id` | VARCHAR(36) | NOT NULL | 学生 ID |
| `subject` | INT | NOT NULL | 学科代码（0-9） |
| `title` | VARCHAR(200) | NULL | 作业标题 |
| `assignment_instructions` | TEXT | NULL | 教师填写的任务详情及要求，Normal 与 PeriodicCheckIn 共用；新建内容最多 2000 字符 |
| `grading_type` | VARCHAR(30) | NULL | Normal 批阅方式：`Percentage` / `Points` / `CommentOnly`；PeriodicCheckIn 为 NULL |
| `max_score` | NUMERIC(10,2) | NULL | `Points` 的满分，范围 0.01–10000；其他批阅方式为 NULL |
| `status` | INT | NOT NULL | 状态：0=Unspecified, 1=Pending, 2=Submitted, 3=Reviewed |
| `deadline` | TIMESTAMPTZ | NULL | 截止时间（Normal 类型使用） |
| `created_at` | TIMESTAMPTZ | NOT NULL | 创建时间 |
| `updated_at` | TIMESTAMPTZ | NULL | 更新时间 |
| `homework_type` | VARCHAR(30) | NOT NULL DEFAULT 'Normal' | 作业类型：Normal / PeriodicCheckIn / PrintThenSubmit(reserved) |
| `period_days` | INT | NULL | 连续打卡天数（仅 PeriodicCheckIn） |
| `start_date` | DATE | NULL | 打卡开始日期（仅 PeriodicCheckIn） |
| `teacher_id` | UUID | NULL | 指派教师 ID（仅 PeriodicCheckIn） |
| `batch_id` | UUID | NULL | 稳定批次标识（仅 PeriodicCheckIn）。同一 CreatePeriodic 请求创建的所有学生 homework 行共享同一 batch_id；Normal 类型与旧数据为 NULL |

## 类型多态契约

| homework_type | 子存储 | 日常粒度 |
|---------------|--------|---------|
| Normal | homework_detail | 一次性 |
| PeriodicCheckIn | homework_daily_submission | 每天一行 |
| PrintThenSubmit | (reserved) | 每天 + print_job |

## 兼容性

- 历史 Normal 行：`homework_type` 默认 `'Normal'`，打卡相关列均为 NULL，不影响现有查询。
- 服务启动时把历史 Normal 的空批阅方式幂等回填为 `Points`、满分 100；新建 Normal 默认同样为 100 分制。
- 新建任务把详情及要求写入 `homework.assignment_instructions`；为兼容旧 Normal 数据，详情读取会回退到 `homework_detail.assignment_instructions`，新建 Normal 同时保留该明细镜像。

## 索引

| 索引名 | 列 | 用途 |
|--------|-----|------|
| `IX_homework_student_id` | `student_id` | 按学生查询 |
| `IX_homework_student_id_subject_status` | `student_id, subject, status` | 复合查询 |
| `IX_homework_status` | `status` | 按状态查询 |
| `IX_homework_created_at` | `created_at` | 按时间排序 |
| `IX_homework_homework_type` | `homework_type` | 按类型过滤 |
| `IX_homework_teacher_id` | `teacher_id` | 按教师查询 |
| `IX_homework_batch_id` | `batch_id` | 按批次聚合（教师列表/学生进度查询） |
