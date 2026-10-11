# Homework — 详细需求规格 (SPEC)

## 功能概述

Homework 服务提供三大能力：

1. **Normal 作业**：一次性作业提交-批阅链路（原 gRPC 9 RPC → 迁移为 HTTP）。教师布置时选择正确率、分数制或仅评语；学生上传图片/备注完成作业，教师按该方案批阅并可再次修改结果。
2. **PeriodicCheckIn 周期性打卡**：教师指派连续 N 天打卡任务，学生每日上传图片，双方查看完成统计；无评分、无补交、仅 `submitted`/`absent` 两种每日状态。
3. **VocabularyPlan 背单词作业**：教师把词汇学习计划布置为作业。Homework 只保存 `planId` 引用，不拥有计划参数、进度或打卡统计（Vocabulary Learning 上下文所有，ADR-0019）；计划存在性与归属由 Teacher Portal 在调用前校验。该类型不能提交、批阅、批注或每日打卡。

本模块的 WebAPI-Only 目标态已冻结在 ADR-003。**所有 API 仅通过 HTTP 协议暴露，禁止新增 gRPC 端点。**

## 1. 接口变更

### 1.1 WebAPI 端点清单（全部 17 个）

#### Normal 作业（9 个，由 gRPC 迁移）

| # | HTTP | 端点 | 身份 | 说明 |
|---|------|------|------|------|
| 1 | POST | `/api/homework` | 教师/管理员 | 创建作业（指派给学生）|
| 2 | GET | `/api/homework/{id}` | 学生/教师/管理员 | 查询作业详情；教师权限由 BFF 按任务所属学生授权，不按创建者授权 |
| 3 | GET | `/api/homework` | 学生/教师/管理员 | 列表查询；教师端按经 BFF 校验的当前学生过滤，不按任务创建教师过滤 |
| 4 | PUT | `/api/homework/{id}` | 教师/管理员 | 更新作业（标题/学科/截止日期）；教师按学生管辖关系授权 |
| 5 | DELETE | `/api/homework/{id}` | 教师/管理员 | 删除作业；教师按学生管辖关系授权 |
| 6 | POST | `/api/homework/{id}/submit` | 学生 | 提交作业（图片+备注）|
| 7 | POST | `/api/homework/{id}/review` | 教师 | 首次批阅或修改批阅结果；Teacher Portal BFF 按任务所属学生的管辖关系授权，不要求批阅教师为任务创建者 |
| 8 | POST | `/api/homework/{id}/process-log` | 系统 | 记录流程日志 |
| 9 | GET | `/api/homework/{id}/process-history` | 学生/教师/管理员 | 查询流程日志；教师按学生管辖关系授权 |

#### PeriodicCheckIn 打卡（6 个，纯 HTTP，无 gRPC 历史）

| # | HTTP | 端点 | 身份 | 说明 |
|---|------|------|------|------|
| 10 | POST | `/api/admin/homework/periodic` | 教师/管理员 | 创建周期性打卡任务 |
| 11 | GET | `/api/student/homework/{id}/calendar` | 学生 | 日历视图（每日提交状态 + 当天图片路径）|
| 12 | POST | `/api/student/homework/{id}/daily-submit` | 学生 | 每日打卡提交（图片，幂等，仅当天）|
| 13 | GET | `/api/admin/homework/{id}/students-progress` | 教师 | 指定管辖学生进度（studentId 由 BFF 校验并注入）|
| 14 | GET | `/api/admin/homework/teacher/periodic-tasks` | 教师 | 当前教师打卡任务列表（teacherId 由 BFF 注入）|
| 15 | GET | `/api/admin/homework/{id}/student-calendar` | 教师 | 单个学生的打卡日历（含每日图片路径，studentId 由 BFF 校验并注入）|

#### VocabularyPlan 背单词作业（2 个，纯 HTTP）

| # | HTTP | 端点 | 身份 | 说明 |
|---|------|------|------|------|
| 16 | POST | `/api/admin/homework/vocabulary-plan` | 教师/管理员 | 布置背单词作业（每名学生一行 homework，引用 planId；operationId 幂等）|
| 17 | POST | `/api/admin/homework/vocabulary-plan/by-plan-ids` | 教师/管理员 | 按 planId 列表查询已布置的 homework 行（≤100 个，供 Portal 判断计划是否已布置）|

> 类型守卫：提交（#6）、批阅（#7）、批注、日历（#11/#15）、每日打卡（#12）、学生进度（#13）对 `VocabularyPlan` 行分别返回 `HOMEWORK_NOT_NORMAL` 或 `HOMEWORK_NOT_PERIODIC`（复用现有错误码，不新增守卫错误码），且不写任何数据。删除沿用 `DELETE /api/homework/{id}`（仅 Pending 可删；删除 homework 行即释放 planId，可重新布置）。教师任务列表（`GET /api/admin/homework/teacher/tasks`）与学生任务列表（`GET /api/homework`）包含 `VocabularyPlan` 行并返回 `planId`（其他类型为 null）；教师打卡批次列表（#14）只含 PeriodicCheckIn。

### 1.2 对应关系（gRPC → HTTP）

| gRPC RPC | → HTTP | 备注 |
|----------|--------|------|
| `CreateHomework` | `POST /api/homework` | DTO 由 proto message 改 JSON body |
| `GetHomework` | `GET /api/homework/{id}` | query: student_id |
| `GetHomeworkList` | `GET /api/homework` | query filters |
| `UpdateHomework` | `PUT /api/homework/{id}` | |
| `DeleteHomework` | `DELETE /api/homework/{id}` | |
| `SubmitHomework` | `POST /api/homework/{id}/submit` | |
| `ReviewHomework` | `POST /api/homework/{id}/review` | |
| `LogHomeworkProcess` | `POST /api/homework/{id}/process-log` | |
| `GetHomeworkProcessHistory` | `GET /api/homework/{id}/process-history` | |

gRPC proto 文件已于 2026-07-12 删除（ADR-003 C6），见 ADR-003。

## 2. 请求 / 响应 DTO（JSON）

所有响应统一信封：

```json
{ "success": true, "data": { ... } }
// 或失败
{ "success": false, "errorCode": "HOMEWORK_NOT_FOUND", "message": "作业不存在" }
```

### 2.1 Normal 作业 DTO

#### CreateHomework（body）

```json
{
  "student_id": "uuid",
  "subject": 1,
  "title": "Unit 1-4 Vocabulary",
  "assignmentInstructions": "完成第 1—5 题并上传清晰照片",
  "gradingType": "Points",
  "maxScore": 150,
  "image_paths": [],
  "comments": "Daily word practice",
  "deadline": "2026-07-20T23:59:59Z"
}
```

响应：`{ "homework_id": "uuid" }`

#### Homework 完整视图

```json
{
  "id": "uuid",
  "student_id": "uuid",
  "teacher_id": "uuid",
  "subject": 1,
  "title": "Unit 1-4",
  "assignmentInstructions": "完成第 1—5 题并上传清晰照片",
  "gradingType": "Points",
  "maxScore": 150,
  "status": "Pending | Submitted | Reviewed",
  "deadline": "2026-07-20T23:59:59Z",
  "created_at": "...",
  "updated_at": "...",
  "homework_type": "Normal | PeriodicCheckIn | VocabularyPlan",
  "planId": "uuid | null",
  "detail": {
    "image_paths": ["uploads/.../photo1.jpg"],
    "comments": "completed",
    "gradeValue": 138.5,
    "reviewComments": "步骤完整"
  }
}
```

`planId` 仅 `VocabularyPlan` 行非空（引用的词汇学习计划）；其他类型为 null。`VocabularyPlan` 行 `gradingType`/`maxScore`/`deadline` 为 null，`detail` 为 null（该类型无提交图片）。

#### UpdateHomework（body，全部可选）

```json
{
  "title": "Updated title",
  "subject": 2,
  "comments": "...",
  "deadline": "2026-07-25T23:59:59Z"
}
```

#### SubmitHomework（body）

```json
{
  "student_id": "uuid",
  "image_paths": ["uploads/.../photo1.jpg", "uploads/.../photo2.jpg"],
  "comments": "All done"
}
```

#### ReviewHomework（body）

```json
{
  "reviewer_id": "uuid",
  "review_comments": "Great work",
  "gradeValue": 138.5
}
```

`reviewer_id` 由受信任的 Teacher Portal BFF 从当前 JWT 注入。BFF 必须先读取任务所属 `student_id`，并通过 Student 服务确认当前教师管辖该学生；任务创建教师不参与批阅授权。Homework 服务据此记录实际批阅教师到 `reviewed_by`。`Percentage` 的 `gradeValue` 范围为 0–100，`Points` 为 0–`maxScore`，均最多两位小数；`CommentOnly` 不传 `gradeValue`。`Submitted` 和 `Reviewed` 均可调用，后者覆盖当前结果并追加修改日志。旧客户端可继续传整数 `score`，仅作为过渡兼容。

#### LogHomeworkProcess（body）

```json
{
  "student_id": "uuid",
  "action": "Submitted | Reviewed | Created",
  "details": "optional context"
}
```

### 2.2 PeriodicCheckIn DTO

#### CreatePeriodic（body）

```json
{
  "student_ids": ["uuid1", "uuid2"],
  "subject": 1,
  "title": "10-day vocab challenge",
  "assignmentInstructions": "每天完成一页练习并上传照片",
  "period_days": 10,
  "start_date": "2026-07-15"
}
```

响应：`{ "homework_ids": ["uuid1", "uuid2"] }`（每个 student 一行 homework）

> **teacher_id 来源**：`teacher_id` **只能由 Teacher Portal BFF 从 JWT claims（`ClaimTypes.NameIdentifier` / `sub`）注入**，Homework 服务**不验证用户 JWT**，只信任内部 BFF 注入值。真实链路：BFF 验证 JWT 和 Teacher 身份 → BFF 从 claims 获取 teacherId → BFF 构造 canonical body 注入 teacherId → Homework 服务信任该值。客户端传入的 `teacher_id` 被忽略或覆盖。

- `student_ids` 由 Teacher Portal BFF 替换为 Student 服务返回的 canonical ID，并按大小写不敏感语义去重，保留第一次出现的顺序。Homework Domain 再做防御性去重，保证每名学生只创建一条 homework。
- `assignmentInstructions` 为两类任务共同的可选详情及要求，去除首尾空白后最多 2000 字符；详情接口在顶层返回，供学生端展示。超过限制返回 `HOMEWORK_INVALID_INSTRUCTIONS`。
- `start_date` 必须是严格的 `yyyy-MM-dd` 字符串。BFF 使用 invariant culture 校验并按同一格式转发；格式错误或不存在的日期返回 `HOMEWORK_INVALID_DATE`，null 或非字符串返回 `HOMEWORK_INVALID_REQUEST`。

#### DailySubmit（body）

```json
{
  "sub_date": "2026-07-15",
  "image_paths": ["uploads/homework_daily/.../photo.jpg"],
  "timezone_offset_minutes": 480
}
```

- `timezone_offset_minutes` 表示从 UTC 转换到用户本地时间需要加的分钟数（东时区为正，如 UTC+8 传 `480`）。
- `sub_date` 必须是严格的 `yyyy-MM-dd` 字符串。BFF 使用 invariant culture 校验并按同一格式转发；格式错误或不存在的日期返回 `HOMEWORK_INVALID_DATE`，null 或非字符串返回 `HOMEWORK_INVALID_REQUEST`。
- 仅允许提交当天（按该偏移转换的用户本地时区判断，当天 23:59 前均算当天）。
- 幂等：同一 `homework_id + student_id + sub_date` 重复提交 → 覆盖 image_paths + submitted_at。
- 不允许补交：非今天日期直接返回 `HOMEWORK_NOT_TODAY`。

响应（统一信封）：

```json
{
  "success": true,
  "data": {
    "id": "uuid",
    "homeworkId": "uuid",
    "studentId": "uuid",
    "subDate": "2026-07-15",
    "imagePaths": ["uploads/homework_daily/.../photo.jpg"],
    "status": "submitted",
    "submittedAt": "2026-07-15T08:30:00Z",
    "createdAt": "2026-07-15T08:30:00Z"
  }
}
```

#### CalendarView（response）

序列化为 camelCase（服务未配置 `PropertyNamingPolicy`，走 ASP.NET Core 默认策略）：

```json
{
  "requiredDays": 10,
  "windowStart": "2026-07-15",
  "windowEnd": "2026-07-24",
  "submissions": [
    { "date": "2026-07-15", "status": "submitted", "imageCount": 2, "imagePaths": ["uploads/homework_daily/a.jpg", "uploads/homework_daily/b.jpg"] },
    { "date": "2026-07-16", "status": "absent",    "imageCount": 0, "imagePaths": [] },
    { "date": "2026-07-17", "status": "submitted", "imageCount": 1, "imagePaths": ["uploads/homework_daily/c.jpg"] }
  ]
}
```

- `status` 仅 `submitted` / `absent` 两种。
- `imagePaths` 为当天已提交的图片路径，`absent` 的日期恒为空数组。学生端据此回看已完成的打卡，无需再打开提交界面。

#### StudentCalendarForTeacher（`GET /api/admin/homework/{id}/student-calendar`）

query: `studentId`（BFF 校验学生归属后注入 canonical 值）。

响应体与 `CalendarView` 完全一致（同一 `CalendarViewModel`），教师据此查看该学生每日提交的打卡照片。

- `{id}` 传批次的 `representativeHomeworkId` 即可。PeriodicCheckIn 每名学生一行 homework，服务端按 `BatchId`（legacy 行按任务配置签名）在批次内定位 `studentId` 自己那行，再构建日历；不会误用代表行的提交记录。
- Teacher Portal BFF 先校验当前教师管辖 `studentId`；Homework 再校验批次内确实存在该学生行。任务创建教师不参与只读授权，legacy 行仍通过包含创建教师的完整批次签名避免错误合并。
- 教师视角只读，不提供任何打卡写操作。

| 场景 | HTTP | errorCode |
|------|------|-----------|
| `studentId` 缺失或为空 GUID | 400 | `HOMEWORK_STUDENT_IDS_REQUIRED` |
| 作业不存在 / 学生不在该批次内 | 404 | `HOMEWORK_NOT_FOUND` |
| 作业非 PeriodicCheckIn | 400 | `HOMEWORK_NOT_PERIODIC` |

#### StudentProgress（response）

```json
[
  {
    "student_id": "uuid",
    "student_name": "...",
    "actual_days": 7,
    "required_days": 10,
    "completion_rate": 0.70,
    "last_submitted_on": "2026-07-24"
  }
]
```

#### TeacherPeriodicTasks（response）

教师打卡任务批次列表。一个批次 = 一次教师指派请求（一个 `batch_id`），而不是"一名学生 = 一个列表项"。
按任务批次分页和计数（`pageMeta.totalCount` 和 `totalPages` 按批次数计算）。

```json
{
  "success": true,
  "data": {
    "items": [
      {
        "batchId": "uuid",
        "representativeHomeworkId": "uuid",
        "title": "10天单词挑战",
        "subject": 1,
        "startDate": "2026-07-15",
        "periodDays": 10,
        "createdAt": "2026-07-15T08:30:00Z",
        "studentCount": 3,
        "homeworkType": "PeriodicCheckIn"
      }
    ],
    "pageMeta": { "page": 1, "size": 20, "totalCount": 1, "totalPages": 1 }
  }
}
```

- `batchId`：稳定批次标识。新数据非空；旧数据（`batch_id` 为 NULL）为 null。
- `representativeHomeworkId`：该批次第一个学生 homework 行 id，用于打开学生进度查看。
- `studentCount`：该批次 distinct student 数；历史重复 homework 行不重复计数。
- 列表按 `startDate` 降序 + `createdAt` 降序 + `representativeHomeworkId` 稳定排序。
- `subject` 过滤在批次查询中生效。

### 2.3 VocabularyPlan DTO

#### CreateVocabularyPlan（body）

```json
{
  "teacherId": "uuid",
  "title": "Unit 1-4 背单词",
  "assignmentInstructions": "每天完成计划内单词复习",
  "items": [
    { "studentId": "uuid", "planId": "uuid" }
  ],
  "operationId": "uuid"
}
```

响应：`{ "homework_ids": ["uuid", ...] }`（每名学生一行 homework，同一请求共享一个新 `batch_id`）

- `teacherId` 与 PeriodicCheckIn 相同，只能由 Teacher Portal BFF 从 JWT claims 注入；BFF 还须在调用前校验教师英语学科权限、管辖学生以及计划归属（Homework 不校验计划存在性，ADR-0002 信任模型）。
- `subject` 固定为英语（3），`startDate`/`periodDays`/`deadline`/`gradingType`/`maxScore` 为空：完成窗口与要求由计划本身决定，Homework 不保存计划参数。
- `items` 为空、`studentId` 空或非 GUID → 400 `HOMEWORK_STUDENT_IDS_REQUIRED`；`planId`/`operationId` 缺失或非法 GUID → 400 `HOMEWORK_INVALID_REQUEST`。
- 同一请求内：完全重复的 `(studentId, planId)` 对去重；同一 `studentId` 出现两个不同 `planId` → 400 `HOMEWORK_INVALID_REQUEST`；同一 `planId` 出现给两名学生 → 409 `HOMEWORK_PLAN_ALREADY_ASSIGNED`。
- **operationId 幂等**：同一 `operationId` 重放时按其已有行比对 `(studentId, planId)` 集合与 `title`（studentId 大小写不敏感）：一致 → 返回首次创建的 `homework_ids`，不写任何数据；不一致 → 409 `HOMEWORK_OPERATION_CONFLICT`。
- **防重复布置**：同一 `planId` 已有 `VocabularyPlan` homework 行 → 409 `HOMEWORK_PLAN_ALREADY_ASSIGNED`（部分唯一索引 `UX_homework_plan_id` 兜底并发窗口；homework 行删除即释放该 planId）。
- 请求在保存前校验失败不写任何数据；保存本身是单个 EF 事务，冲突或失败时整体回滚。

#### ByPlanIds（body）

```json
{ "planIds": ["uuid", "uuid"] }
```

响应：`{ "items": [HomeworkModel...], "totalCount": n }`（只返回 `VocabularyPlan` 行，确定性按 planId → createdAt → id 排序）

- 供 Teacher Portal 判断某计划是否已被布置。`planIds` 为空 → 400；超过 100 个 → 400；非法 GUID → 400（均 `HOMEWORK_INVALID_REQUEST`）。

## 3. 错误码表

| HTTP | errorCode | 触发场景 |
|------|-----------|---------|
| 400 | `HOMEWORK_STUDENT_IDS_REQUIRED` | 创建时 student_id(s) 为空 |
| 400 | `HOMEWORK_INVALID_SUBJECT` | subject 越界（<0 或 >9）|
| 400 | `HOMEWORK_IMAGE_OR_COMMENT_REQUIRED` | **学生提交时** image+备注同时为空（创建 Normal 作业不再触发）|
| 400 | `HOMEWORK_INVALID_PERIOD_DAYS` | periodDays <= 0 |
| 400 | `HOMEWORK_NOT_PERIODIC` | DailySubmit 作业类型不是 PeriodicCheckIn |
| 400 | `HOMEWORK_OUT_OF_RANGE` | DailySubmit 日期不在任务窗口内 |
| 400 | `HOMEWORK_NOT_TODAY` | DailySubmit 日期不是今天（按用户本地时区）|
| 400 | `HOMEWORK_INVALID_DATE` | startDate/subDate 不是严格 `yyyy-MM-dd` 或日期不存在 |
| 400 | `HOMEWORK_INVALID_REQUEST` | 日期字段为 null/非字符串，或其他 JSON 类型/重复字段冲突；VocabularyPlan 的 planId/operationId 缺失或非法 GUID、同请求一名学生两个计划、by-plan-ids 越界 |
| 400 | `HOMEWORK_INVALID_IMAGE_COUNT` | Normal 单次新增超过 9 张、累计超过 30 张，或 DailySubmit 图片超过 9 张 |
| 400 | `HOMEWORK_INVALID_TIMEZONE` | DailySubmit 时区偏移超出合法范围（-720 ~ +840 分钟）|
| 400 | `HOMEWORK_TEACHER_ID_REQUIRED` | 教师列表缺少 teacherId，或 VocabularyPlan 创建缺少/非法 teacherId |
| 409 | `HOMEWORK_PLAN_ALREADY_ASSIGNED` | VocabularyPlan：同一 planId 已有 homework 行（含并发竞态由 `UX_homework_plan_id` 兜底）|
| 409 | `HOMEWORK_OPERATION_CONFLICT` | VocabularyPlan：同一 operationId 以不同载荷重放（含并发竞态由 `UX_homework_operation_student` 兜底）|
| 403 | `HOMEWORK_NOT_OWNER` | 非本人操作自己的作业 |
| 403 | `HOMEWORK_FORBIDDEN` | 学生不能 review / 教师不能 submit 他人 |
| 400 | `HOMEWORK_INVALID_GRADING_TYPE` | 批阅方式不是 Percentage / Points / CommentOnly |
| 400 | `HOMEWORK_INVALID_MAX_SCORE` | 分数制满分越界或超过两位小数 |
| 400 | `HOMEWORK_GRADE_VALUE_REQUIRED` | 正确率或分数制作业未填写批阅数值 |
| 400 | `HOMEWORK_GRADE_VALUE_NOT_ALLOWED` | 仅评语作业提交了数值结果 |
| 400 | `HOMEWORK_INVALID_GRADE_VALUE` | 批阅数值越界或超过两位小数 |
| 403 | `HOMEWORK_TASK_NOT_OWNED` | 兼容旧客户端的历史错误码；教师端现行授权不再按任务创建者触发 |
| 403 | `HOMEWORK_NOT_TEACHER` | 非教师访问教师接口 |
| 404 | `HOMEWORK_NOT_FOUND` | 作业不存在 |
| 404 | `HOMEWORK_DETAIL_NOT_FOUND` | 作业无 detail |
| 500 | `HOMEWORK_INTERNAL` | 数据库异常等内部错误 |

## 4. 非功能需求

| NFR | 描述 |
|-----|------|
| NFR-01 | 图片路径由前端通过 OSS presigned URL 上传到 `uploads/`，服务端只存路径引用；不可接受 base64 上传 |
| NFR-02 | DailySubmit 幂等由 DB UNIQUE 约束 + 应用层 upsert 双保险 |
| NFR-03 | 所有操作记录 homework_process_log（Created / Submitted / Reviewed）|
| NFR-04 | 打卡统计按 distinct `sub_date` 计算 `actual_days`；历史重复 homework 行按 Student GUID 合并，完成率最大为 1 |
| NFR-05 | 列表查询分页（page + size），默认 page=1, size=20 |
| NFR-06 | 错误响应 problem-details 风格（参见 ErrorHandling.md）|

## 5. 数据来源

- **主库**：homework / homework_detail / homework_daily_submission / homework_process_log 表（PostgreSQL）
- **图片**：SeaweedFS via S3OssService，路径落 `uploads/` 或 `uploads/homework_daily/{homework_id}/{student_id}/{date}/`
- **师生关系**：不建新关系表；BFF 从 JWT claim（`ClaimTypes.NameIdentifier` / `sub`）识别当前教师，并通过 Student 服务校验任务所属学生在其管辖范围内。homework 的 `teacher_id` 记录创建者，仅作审计和历史批次兼容，不用于教师操作授权
- **身份校验**：homework 服务**完全不配置 JWT 认证**（不调用 `AddRuoyuJwtBearer`、不调用 `UseAuthentication`/`UseAuthorization`、不设 `FallbackPolicy`），信任 BFF 做唯一鉴权边界；BFF controller 全部 `[Authorize]`，未认证请求在 BFF 层被拒
- **结构化错误码**：领域异常统一使用 `HomeworkValidationException(errorCode, message)`，携带稳定 `ErrorCode`（HOMEWORK_* 系列）；端点通过 `MapDomainException` 按 `ErrorCode` 映射 HTTP 状态，不再解析异常消息字符串

## 6. BFF 路由层（Portal 透传）

前端不直连 homework 服务（5009），改为经 Portal BFF 同源访问：

| Portal | BFF 端口 | 前端路由 | BFF 转发目标 | 说明 |
|--------|---------|---------|-------------|------|
| 学生 Portal (user_portal) | 5003 | `/api/homework`、`/api/student/homework` | homework:5009 | BFF 加 `[Authorize]`，转发 body/query（不透传 JWT） |
| 教师 Portal (teacher_portal) | 5004 | `/api/homework`、`/api/admin/homework`、`/api/admin/homework/teacher/periodic-tasks`、`/api/admin/homework/{id}/student-calendar` | homework:5009 | BFF 加 `[Authorize]`，转发 canonical body/query（不透传 JWT）；创建注入 teacherId，列表、进度与学生日历先校验教师管辖关系再注入 studentId |

### BFF 职责边界

- **鉴权拦截**：BFF controller 全部 `[Authorize]`，未认证请求在 BFF 层被拒
- **不透传 JWT**：BFF 不通过 `JwtForwardingHandler` 转发用户 JWT；homework 服务信任 BFF，不做鉴权
- **teacherId 注入**：BFF 从 JWT claims（`ClaimTypes.NameIdentifier` / `sub`）读取 teacherId，注入 periodic create 请求 body 传给 homework 服务
- **studentId 由前端选择**：JWT 无 student_id claim，前端在列表、进度和日历请求中传当前学生；教师 BFF 必须先用 `IStudentInfoFetcher` 确认该学生在当前教师管辖范围内（大小写不敏感匹配），再把 canonical ID 注入 Homework query；未管辖直接 403，不发起转发
- **homework 服务不配置 JWT 认证**：Program.cs 不调用 `AddRuoyuJwtBearer`、不调用 `UseAuthentication`/`UseAuthorization`、不设 `FallbackPolicy`；所有 `/api/admin/homework/*` 和 `/api/student/homework/*` 端点移除 `RequireAuthorization()`，由 BFF 做唯一鉴权边界
- **BFF 转发 path 含 `/api` 前缀**：BFF controller 调用 `HomeworkProxyService.ForwardAsync` 时，path 实参必须以 `api/` 开头（如 `api/homework`、`api/admin/homework/periodic`、`api/student/homework/{id}/calendar`），与 homework 服务注册的 `/api/*` 路由前缀匹配
