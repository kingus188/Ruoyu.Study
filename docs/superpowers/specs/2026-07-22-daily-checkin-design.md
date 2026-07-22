# 每日打卡任务（PeriodicCheckIn 精简版）设计文档

## 背景与目标

在现有 `ruoyu.homework` 服务的 `PeriodicCheckIn` 能力基础上，补全并跑通教师指派、学生每日拍照提交、双方查看打卡日期统计的全栈链路。

本次变更对原 `PeriodicCheckIn` 做**精简重构**：
- 去掉评分/罚分/教师评审逻辑
- 只保留"连续 N 天"一种模式
- 不允许补交，只能提交"今天"（按用户本地时区 23:59 截止）
- 教师和学生均按任务维度查看日历统计

## 现状

`src/services/ruoyu.homework` 已实现一套较完整的 `PeriodicCheckIn` 后端：

- 数据表：`homework` + `homework_daily_submission` + `homework_process_log`
- 5 个 HTTP 端点：`POST /api/admin/homework/periodic`、`GET/POST /api/student/homework/{id}/calendar|daily-submit`、`GET /api/admin/homework/{id}/students-progress`、`POST /api/admin/homework/{id}/review/{studentId}`
- BFF 代理：`teacher_portal` 的 `AdminHomeworkController`、`user_portal` 的 `StudentHomeworkController`
- 前端组件：教师 `CreateTaskModal` / `TaskProgressModal`；学生 `HomeworkList` / `HomeworkDetail` / `CalendarGrid` / `DailySubmitModal`

当前问题：
- 数据模型携带评分/罚分/评审字段，与本次需求不符
- `DailySubmitModal` 仅支持单张图片上传
- 创建任务时仍有"窗口天数/评分模式"等冗余选项
- 后端对"只能提交今天"和"不可补交"没有强校验

## 设计决策

| 决策点 | 结论 | 原因 |
|--------|------|------|
| 是否独立服务 | 否，复用 `ruoyu.homework` | ADR-002 已决策打卡是 homework 的多态扩展 |
| 评分系统 | 完全移除 | 需求只要求"是否提交"的统计 |
| 打卡模式 | 仅"连续 N 天" | 需求明确：开始日期 + 连续 N 天 |
| 补交 | 不允许 | 用户明确确认 |
| 截止时间 | 用户本地时区当天 23:59 | 用户明确确认 |
| 每日照片 | 支持多张（最多 9 张） | 复用现有上传组件 |
| 查看维度 | By Task | 每个学生任务独立，教师按任务看进度 |

## 数据模型变更

### `homework` 表

保留：
- `id`, `student_id`, `subject`, `title`, `status`, `created_at`, `updated_at`
- `homework_type` = `'PeriodicCheckIn'`
- `period_days` INT：连续 N 天
- `start_date` DATE：开始日期
- `teacher_id` UUID：指派教师

移除：
- `window_days`
- `scoring_model`
- `period_mode`

### `homework_daily_submission` 表

保留：
- `id`, `homework_id`, `student_id`, `sub_date`, `image_paths`, `status`, `submitted_at`, `created_at`
- `status` 取值仅两种：`submitted` / `absent`

移除：
- `score`
- `penalty`
- `reviewed_by`
- `reviewed_at`

### `homework_process_log`

不变，记录 `Created` / `Submitted`。

## API 变更

### 保留并调整

#### 1. 创建打卡任务

```
POST /api/admin/homework/periodic
```

请求体：

```json
{
  "studentIds": ["uuid1", "uuid2"],
  "subject": 1,
  "title": "10天背单词",
  "periodDays": 10,
  "startDate": "2026-07-22"
}
```

响应：

```json
{
  "homework_ids": ["uuid1", "uuid2"]
}
```

说明：
- `teacherId` 由 BFF 从 JWT claims 注入，前端不传
- `startDate` 默认当天，允许未来某天
- 为每个学生创建一条 `homework` 记录

#### 2. 学生日历视图

```
GET /api/student/homework/{id}/calendar?studentId=xxx
```

响应：

```json
{
  "required_days": 10,
  "window_start": "2026-07-22",
  "window_end": "2026-07-31",
  "submissions": [
    { "date": "2026-07-22", "status": "submitted", "image_count": 2 },
    { "date": "2026-07-23", "status": "absent", "image_count": 0 }
  ]
}
```

#### 3. 每日打卡提交

```
POST /api/student/homework/{id}/daily-submit
```

请求体：

```json
{
  "studentId": "uuid",
  "subDate": "2026-07-22",
  "imagePaths": ["uploads/.../a.jpg", "uploads/.../b.jpg"],
  "timezoneOffsetMinutes": -480
}
```

校验规则：
1. 作业存在且类型为 `PeriodicCheckIn`
2. `subDate` 等于该用户时区的"今天"
3. `subDate` 在 `[start_date, start_date + period_days - 1]` 范围内
4. 学生是该作业的 `student_id`
5. 幂等：同一天重复提交覆盖 `image_paths` 和 `submitted_at`

#### 4. 教师查看学生进度

```
GET /api/admin/homework/{id}/students-progress
```

响应：

```json
[
  {
    "student_id": "uuid",
    "student_name": "张三",
    "actual_days": 7,
    "required_days": 10,
    "completion_rate": 0.70,
    "last_submitted_on": "2026-07-28"
  }
]
```

### 删除

- `POST /api/admin/homework/{id}/review/{studentId}`
- 对应 BFF 代理方法

## 前端变更

### 教师 Portal

1. **`CreateTaskModal.vue`**
   - 移除"打卡模式"选择
   - 移除"窗口天数"输入
   - 移除"评分模式"选择
   - 保留：学生多选、学科、标题、开始日期、连续 N 天

2. **`TaskProgressModal.vue`**
   - 移除"总分"列
   - 保留：学生姓名、已完成/要求天数、完成率、最后提交日

3. **`RecordList.vue`** / **`RecordCard.vue`**
   - 作业本列表继续展示打卡任务，点击后进入详情

### 学生 Portal

1. **`HomeworkDetail.vue`**
   - 打卡任务详情展示：标题、学科、状态、打卡日历、今日签到按钮
   - 不展示评分/评语

2. **`CalendarGrid.vue`**
   - 只保留"已提交 / 未提交"两种图例
   - 顶部统计：要求天数 / 已完成 / 完成百分比 / 今日日期
   - 未来日期禁用，过去日期不可点击（不可补交）

3. **`DailySubmitModal.vue`**
   - 从单张上传改为复用现有"多图上传"组件
   - 支持摄像头 + 相册选择
   - 最多 9 张图片

4. **`useHomework.ts`（学生端）**
   - 更新 `CalendarDay` 类型：移除 `score` / `penalty`
   - `dailySubmit` 增加 `timezoneOffsetMinutes` 字段

### 图片上传

复用现有 `/api/image/upload-part` BFF 端点：
- 上传成功后拿到 `ossPath`
- 把路径数组传给 `daily-submit`

## 数据流

1. 教师登录 → 进入"作业本" → 点击"新建任务" → 选择"打卡任务" → 填写信息 → 创建
2. 后端为每个选中学生在 `homework` 表创建一行 `PeriodicCheckIn` 记录
3. 学生登录 → 进入作业列表 → 打开打卡任务详情 → 查看日历
4. 学生点击"今日签到" → 拍照/选图 → 上传到 OSS → 调用 `daily-submit`
5. 后端写入/更新 `homework_daily_submission`，首次提交后将 `homework.status` 置为 `Submitted`
6. 教师打开"查看进度" → 后端聚合该任务所有学生的提交 → 返回日历统计

## 错误处理

| errorCode | 场景 | HTTP |
|-----------|------|------|
| `HOMEWORK_STUDENT_IDS_REQUIRED` | 未选择学生 | 400 |
| `HOMEWORK_INVALID_SUBJECT` | 学科越界 | 400 |
| `HOMEWORK_INVALID_PERIOD_DAYS` | periodDays < 1 | 400 |
| `HOMEWORK_NOT_PERIODIC` | 对非打卡任务调用打卡接口 | 400 |
| `HOMEWORK_INVALID_DATE` | 日期格式错误 | 400 |
| `HOMEWORK_NOT_TODAY` | subDate 不是用户时区的今天 | 400 |
| `HOMEWORK_OUT_OF_RANGE` | subDate 不在任务日期范围内 | 400 |
| `HOMEWORK_NOT_OWNER` | 学生操作了他人的作业 | 403 |
| `HOMEWORK_NOT_FOUND` | 作业不存在 | 404 |
| `HOMEWORK_INTERNAL` | 内部错误 | 500 |

## 后端关键改动清单

### 实体与模型

- `HomeworkEntity.cs` / `HomeworkModel.cs`
  - 移除 `WindowDays`、`ScoringModel`、`PeriodMode`
- `HomeworkDailySubmissionEntity.cs` / `HomeworkDailySubmissionModel.cs`
  - 移除 `Score`、`Penalty`、`ReviewedBy`、`ReviewedAt`
- `HomeworkEnums.cs`
  - 简化 `SubmissionStatus`：保留 `Submitted`、`Absent`

### 仓储

- `IHomeworkDailySubmissionRepository` / 实现
  - 移除与 score/penalty/review 相关的方法
- `IHomeworkRepository`
  - 移除 `GetSiblingsByTaskConfigAsync` 中基于 `window_days`/`scoring_model` 的匹配，改为基于 `teacher_id + title + start_date + period_days`

### 领域服务

- `HomeworkDomainService.cs`
  - `CreatePeriodicTaskAsync`：调整参数，移除评分相关字段
  - `GetCalendarAsync`：返回精简日历，无 score/penalty
  - `DailySubmitAsync`：增加"只能今天"和"日期范围内"校验
  - `GetStudentsProgressAsync`：移除评分计算，只统计完成天数和完成率
  - 删除 `ReviewPeriodicAsync`
  - 删除 `CalculateScore`

### HTTP 端点

- `PeriodicCheckInEndpoints.cs`
  - 调整 DTO
  - 删除 `ReviewPeriodic` 端点
  - `DailySubmit` 接收 `timezoneOffsetMinutes`

### 数据库初始化

- `DatabaseInitializer.cs`
  - 新环境建表时不再包含已移除字段
  - 旧环境通过 `EnsureHomeworkColumnsAsync` 保留历史列，新增逻辑不依赖这些列

## 测试计划

### 后端单元测试

重写 `PeriodicCheckInDomainServiceTests`：
1. 创建打卡任务成功，每个学生一条 homework
2. 创建时 `periodDays < 1` 抛校验异常
3. 日历视图覆盖任务日期范围，未提交日期为 `absent`
4. `DailySubmit` 在任务范围内且为今天时成功
5. `DailySubmit` 非今天返回 `HOMEWORK_NOT_TODAY`
6. `DailySubmit` 超出范围返回 `HOMEWORK_OUT_OF_RANGE`
7. 同一天重复提交幂等覆盖图片
8. 进度统计返回正确 `actual_days` / `required_days` / `completion_rate`

### 回归测试

- `NormalHttpEndpointsTests`：确保 Normal 作业创建/提交/批阅不受影响
- `HomeworkDomainServiceTests`：原有 Normal 作业测试通过

### 前端手动验证

1. 教师创建打卡任务（默认今天开始、连续 N 天）
2. 学生看到任务，进入详情
3. 学生今日签到上传多张图片
4. 日历刷新显示"已提交"
5. 教师查看进度，显示完成天数和完成率
6. 非今日日期不可提交

## 兼容性与迁移

- 本次为破坏性重构，假设生产环境尚无 `PeriodicCheckIn` 实际数据
- 若已有历史数据，需额外迁移脚本清理/迁移 `score`/`penalty`/`reviewed_*` 字段
- Normal 作业链路完全不受影响

## 参考文档

- `src/services/ruoyu.homework/docs/modules/Homework/01-FEATURE.md`
- `src/services/ruoyu.homework/docs/modules/Homework/02-SPEC.md`
- `src/services/ruoyu.homework/docs/modules/Homework/03-DESIGN.md`
- `src/services/ruoyu.homework/docs/overview/ADR-002-periodic-checkin-via-homework.md`
- `src/services/ruoyu.homework/docs/database/tables/homework.md`
- `src/services/ruoyu.homework/docs/database/tables/homework_daily_submission.md`
