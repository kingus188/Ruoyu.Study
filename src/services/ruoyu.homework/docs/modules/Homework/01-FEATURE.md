# Homework — 功能概述 (FEATURE)

## 功能概述

Homework 服务管理学生作业全生命周期，支持两种作业类型：

1. **Normal**：一次性作业。教师创建并确定批阅方式 → 学生提交（图片+备注）→ 教师批阅或修改结果。
2. **PeriodicCheckIn**：周期性打卡任务。教师指派 N 天任务 → 学生每日上传图片 → 系统按完成率+日均评分 → 教师评审。

作业提交统一视为"提交作业"概念：每次 Normal Submit 或 DailySubmit 都是一次"提交"动作。

## 用户故事

### 教师侧

- **作为教师**：我可以给学生创建一次性作业（含截止日期、备注要求），并查询提交结果。
- **作为教师**：我可以给学生指派一个持续 N 天的打卡任务（如"连续10天背单词"），指定评分模型（完成率/日均/手动）。
- **作为教师**：我可以为一次性作业选择正确率、分数制或仅评语，批阅后仍可修改当前结果。
- **作为教师**：我可以评审打卡任务，为每日提交打分 + 写总评。
- **作为教师**：我可以查看一个打卡任务的全部学生进度（每日状态、完成率、总分）。
- **作为教师**：我可以查看某个学生的打卡日历，并看到他每天上传的打卡照片。

### 学生侧

- **作为学生**：我可以查看教师布置给我的作业列表和详情。
- **作为学生**：我可以提交作业，上传多张图片 + 备注。
- **作为学生**：我可以每天对打卡任务提交一张图片证明（幂等：重复提交覆盖当日）。
- **作为学生**：我可以查看打卡任务的日历视图（每日状态、扣分、得分）。

## 功能需求

### FR：Normal 作业

- **FR-01**：教师创建作业（指定学生、学科、年级、标题、截止日期、备注要求）。
- **FR-02**：学生/教师查询作业列表（分页 + 按学科/年级/状态/日期过滤）。
- **FR-03**：学生/教师查询单个作业详情（图片 + 备注 + 状态）。
- **FR-04**：教师更新作业（标题/学科/截止日期/备注可选字段）。
- **FR-05**：教师/管理员删除作业（流程日志保留）。
- **FR-06**：学生提交作业（多张图片 + 备注，至少之一非空）。
- **FR-07**：教师按布置时确定的方案批阅作业（正确率 / 分数 / 仅评语），首次更新 status = Reviewed；Reviewed 可再次覆盖结果。
- **FR-08**：自动记录流程日志（Created / Submitted / Reviewed）。
- **FR-09**：查询流程日志历史（按作业聚合的时间线）。

### FR：PeriodicCheckIn 打卡

- **FR-10**：教师创建 N 天打卡任务（指定多个学生、period_mode、scoring_model）。
- **FR-11**：学生查看日历视图（每日提交状态、扣分、得分）。
- **FR-12**：学生每日提交打卡（多张图片，幂等：同日重复提交覆盖）。
- **FR-13**：系统自动计算评分（completion_rate×60 + avg_daily×30 - penalty + bonus）。
- **FR-14**：教师查看全部学生进度（汇总完成率、总分、最后提交日）。
- **FR-15**：教师评审打卡任务（每日打分 + 总分手动覆盖 + 总评）。
- **FR-16**：教师查看单个学生的打卡日历（含每日提交的图片路径），用于查看该生上传的打卡照片；只读，不含写操作。

## 验收条件

| AC | 描述 |
|----|------|
| AC-01 | 教师能通过 HTTP（非 gRPC）创建 Normal 作业 |
| AC-02 | 学生能查询自己的作业列表（不含他人）|
| AC-03 | 学生提交作业后 status = Submitted |
| AC-04 | 教师批阅后 status = Reviewed，grade_value 按方案写入；再次批阅保持 Reviewed 并更新当前结果 |
| AC-05 | 流程日志记录三种操作（Created/Submitted/Reviewed）|
| AC-06 | 教师能通过 HTTP 创建 PeriodicCheckIn 任务（period_days ≥ 1）|
| AC-07 | 学生每日提交打卡（图片上传 + 幂等覆盖）|
| AC-08 | 日历视图正确显示每日 sub_status（submitted/late/absent）|
| AC-09 | 评分公式输出正确（按 ADR-002 §评分引擎）|
| AC-10 | 中断打卡任务不导致作业失败，但 completion_rate 自然降低 |
| AC-11 | 教师评审后 final_score 可手动覆盖 |
| AC-12 | 所有 14 个 HTTP 端点返回统一信封 `{ success, data/errorCode, message }` |
| AC-13 | 错误码符合 02-SPEC §3（HOMEWORK_* 系列）|
| AC-14 | homework.proto 存量 RPC 在迁移前保持运行（零回归）|

## 非功能需求

| NFR | 描述 |
|-----|------|
| NFR-01 | 上传接口只接受图片路径引用，拒绝 base64 |
| NFR-02 | DailySubmit 幂等（DB UNIQUE + 应用层 upsert 双层）|
| NFR-03 | ProcessLog 记录全生命周期（含 penalty events）|
| NFR-04 | 评分 static internal method 直接 UT 覆盖 |
| NFR-05 | 列表分页（默认 page=1 size=20）|
| NFR-06 | 错误响应 problem-details 风格 |

## 数据来源

- **主库**：homework + homework_detail + homework_daily_submission + homework_process_log（PostgreSQL）
- **OSS 图片**：SeaweedFS via S3OssService，路径规则见 [一次性作业生命周期](./NormalHomeworkLifecycle.md) 与 [周期性打卡提交](./PeriodicCheckInSubmission.md)
- **作业类型**：homework.homework_type 字段 discriminator（Normal / PeriodicCheckIn）
- **师生关系**：不建新关系表，依赖 JWT claim + TeacherPortalStudentContext

## 接口清单

| 组件 | 影响 |
|------|------|
| `NormalHttpEndpoints.cs` | 9 个 Normal HTTP 端点（gRPC 已下线） |
| `PeriodicCheckInEndpoints.cs` | 5 个打卡 HTTP 端点 |
| `HomeworkDomainService.cs` | Normal 9 个方法 + PeriodicCheckIn 5 个方法 + 评分引擎 |
| `HomeworkHttpResponse.cs` | 统一响应信封 helper |

## 文档索引

| 文档 | 说明 |
|------|------|
| [01-FEATURE.md](./01-FEATURE.md) | 功能概述（本文档）|
| [02-SPEC.md](./02-SPEC.md) | HTTP API 规格、DTO、错误码 |
| [03-DESIGN.md](./03-DESIGN.md) | 架构设计、数据流 |
| [04-TASKS.md](./04-TASKS.md) | 任务清单、依赖图 |
| [05-TESTS.md](./05-TESTS.md) | 测试清单、FR/AC 映射 |
| [06-CONVENTIONS.md](./06-CONVENTIONS.md) | 命名、日志、错误消息约定 |
