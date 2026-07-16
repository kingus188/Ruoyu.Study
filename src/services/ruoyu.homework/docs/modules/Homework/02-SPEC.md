# Homework — 详细需求规格 (SPEC)

## 功能概述

Homework 服务提供两大能力：

1. **Normal 作业**：一次性作业提交-批阅链路（原 gRPC 9 RPC → 迁移为 HTTP）。学生上传图片/备注完成作业，教师批阅打分。
2. **PeriodicCheckIn 周期性打卡**：教师指派 N 天打卡任务，学生每日上传图片，系统按 completion_rate + daily_avg 评分。

本模块的 WebAPI-Only 目标态已冻结在 ADR-003。**所有 API 仅通过 HTTP 协议暴露，禁止新增 gRPC 端点。**

## 1. 接口变更

### 1.1 WebAPI 端点清单（全部 14 个）

#### Normal 作业（9 个，由 gRPC 迁移）

| # | HTTP | 端点 | 身份 | 说明 |
|---|------|------|------|------|
| 1 | POST | `/api/homework` | 教师/管理员 | 创建作业（指派给学生）|
| 2 | GET | `/api/homework/{id}` | 学生/教师/管理员 | 查询作业详情 |
| 3 | GET | `/api/homework` | 学生/教师/管理员 | 列表查询（按身份过滤）|
| 4 | PUT | `/api/homework/{id}` | 教师/管理员 | 更新作业（标题/学科/截止日期）|
| 5 | DELETE | `/api/homework/{id}` | 教师/管理员 | 删除作业 |
| 6 | POST | `/api/homework/{id}/submit` | 学生 | 提交作业（图片+备注）|
| 7 | POST | `/api/homework/{id}/review` | 教师 | 批阅打分 |
| 8 | POST | `/api/homework/{id}/process-log` | 系统 | 记录流程日志 |
| 9 | GET | `/api/homework/{id}/process-history` | 学生/教师/管理员 | 查询流程日志 |

#### PeriodicCheckIn 打卡（5 个，纯 HTTP，无 gRPC 历史）

| # | HTTP | 端点 | 身份 | 说明 |
|---|------|------|------|------|
| 10 | POST | `/api/admin/homework/periodic` | 教师/管理员 | 创建周期性打卡任务 |
| 11 | GET | `/api/student/homework/{id}/calendar` | 学生 | 日历视图（每日提交状态）|
| 12 | POST | `/api/student/homework/{id}/daily-submit` | 学生 | 每日打卡提交（图片，幂等）|
| 13 | GET | `/api/admin/homework/{id}/students-progress` | 教师 | 全部学生进度 |
| 14 | POST | `/api/admin/homework/{id}/review/{studentId}` | 教师 | 评审打卡（每日打分+总分）|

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
  "status": "Pending | Submitted | Reviewed",
  "deadline": "2026-07-20T23:59:59Z",
  "created_at": "...",
  "updated_at": "...",
  "homework_type": "Normal | PeriodicCheckIn",
  "detail": {
    "image_paths": ["uploads/.../photo1.jpg"],
    "comments": "completed"
  }
}
```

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
  "score": 95
}
```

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
  "period_mode": "window_grace",
  "period_days": 10,
  "window_days": 12,
  "start_date": "2026-07-15",
  "scoring_model": "completion_rate"
}
```

响应：`[{ "homework_id": "uuid" }]`（每个 student 一行 homework）

> **teacher_id 来源**：由后端 endpoint 从 JWT claim（`ClaimTypes.NameIdentifier` / `sub`）解析，前端 body 不再传递 `teacher_id`。若旧客户端仍在 body 中传 `teacher_id`，则作为 fallback（仅在 claim 缺失时使用）。

#### DailySubmit（body）

```json
{
  "date": "2026-07-15",
  "image_paths": ["uploads/homework_daily/.../photo.jpg"],
  "comments": "Day 1 done"
}
```

幂等：同一 `homework_id + student_id + date` 重复提交 → 覆盖 image_paths + submitted_at。

#### CalendarView（response）

```json
{
  "homework_id": "uuid",
  "required_days": 10,
  "window_start": "2026-07-15",
  "window_end": "2026-07-26",
  "submissions": [
    { "date": "2026-07-15", "status": "submitted", "image_count": 1, "score": null, "penalty": 0 },
    { "date": "2026-07-16", "status": "late",       "image_count": 1, "score": null, "penalty": 0.5 },
    { "date": "2026-07-17", "status": "absent",     "image_count": 0, "score": null, "penalty": 1.0 }
  ]
}
```

#### StudentProgress（response）

```json
[
  {
    "student_id": "uuid",
    "student_name": "...",
    "actual_days": 7,
    "required_days": 10,
    "completion_rate": 0.70,
    "final_score": 68.5,
    "status": "Pending | Reviewed",
    "last_submitted_on": "2026-07-24"
  }
]
```

#### ReviewPeriodic（body）

```json
{
  "daily_scores": [
    { "date": "2026-07-15", "score": 100, "comment": "Perfect" },
    { "date": "2026-07-16", "score": 80,  "comment": "Minor errors" }
  ],
  "overall_comment": "Great improvement"
}
```

## 3. 错误码表

| HTTP | errorCode | 触发场景 |
|------|-----------|---------|
| 400 | `HOMEWORK_STUDENT_IDS_REQUIRED` | 创建时 student_id(s) 为空 |
| 400 | `HOMEWORK_INVALID_SUBJECT` | subject 越界（<0 或 >9）|
| 400 | `HOMEWORK_IMAGE_OR_COMMENT_REQUIRED` | **学生提交时** image+备注同时为空（创建 Normal 作业不再触发）|
| 400 | `HOMEWORK_INVALID_PERIOD_DAYS` | periodDays <= 0 |
| 400 | `HOMEWORK_INVALID_WINDOW_DAYS` | windowDays < periodDays |
| 400 | `HOMEWORK_NOT_PERIODIC` | DailySubmit 作业类型不是 PeriodicCheckIn |
| 400 | `HOMEWORK_INVALID_DATE` | DailySubmit 日期格式错误 |
| 403 | `HOMEWORK_NOT_OWNER` | 非本人操作自己的作业 |
| 403 | `HOMEWORK_FORBIDDEN` | 学生不能 review / 教师不能 submit 他人 |
| 404 | `HOMEWORK_NOT_FOUND` | 作业不存在 |
| 404 | `HOMEWORK_DETAIL_NOT_FOUND` | 作业无 detail |
| 409 | `HOMEWORK_ALREADY_REVIEWED` | 已批阅的作业重复提交 |
| 500 | `HOMEWORK_INTERNAL` | 数据库异常等内部错误 |

## 4. 非功能需求

| NFR | 描述 |
|-----|------|
| NFR-01 | 图片路径由前端通过 OSS presigned URL 上传到 `uploads/`，服务端只存路径引用；不可接受 base64 上传 |
| NFR-02 | DailySubmit 幂等由 DB UNIQUE 约束 + 应用层 upsert 双保险 |
| NFR-03 | 所有操作记录 homework_process_log（Created / Submitted / Reviewed / penalty events）|
| NFR-04 | 评分计算在 HomeworkDomainService 内 static 方法，internal 可测试 |
| NFR-05 | 列表查询分页（page + size），默认 page=1, size=20 |
| NFR-06 | 错误响应 problem-details 风格（参见 ErrorHandling.md）|

## 5. 数据来源

- **主库**：homework / homework_detail / homework_daily_submission / homework_process_log 表（SQLite）
- **图片**：SeaweedFS via S3OssService，路径落 `uploads/` 或 `uploads/homework_daily/{homework_id}/{student_id}/{date}/`
- **师生关系**：不建新关系表；teacher_id 由 BFF 从 JWT claim（`ClaimTypes.NameIdentifier` / `sub`）解析后注入 body 传给 homework 服务，前端不传递
- **身份校验**：homework 服务**完全不配置 JWT 认证**（不调用 `AddRuoyuJwtBearer`、不调用 `UseAuthentication`/`UseAuthorization`、不设 `FallbackPolicy`），信任 BFF 做唯一鉴权边界；BFF controller 全部 `[Authorize]`，未认证请求在 BFF 层被拒

## 6. BFF 路由层（Portal 透传）

前端不直连 homework 服务（5009），改为经 Portal BFF 同源访问：

| Portal | BFF 端口 | 前端路由 | BFF 转发目标 | 说明 |
|--------|---------|---------|-------------|------|
| 学生 Portal (user_portal) | 5003 | `/api/homework`、`/api/student/homework` | homework:5009 | BFF 加 `[Authorize]`，转发 body/query（不透传 JWT） |
| 教师 Portal (teacher_portal) | 5004 | `/api/homework`、`/api/admin/homework` | homework:5009 | BFF 加 `[Authorize]`，转发 body/query（不透传 JWT） |

### BFF 职责边界

- **鉴权拦截**：BFF controller 全部 `[Authorize]`，未认证请求在 BFF 层被拒
- **不透传 JWT**：BFF 不通过 `JwtForwardingHandler` 转发用户 JWT；homework 服务信任 BFF，不做鉴权
- **teacherId 注入**：BFF 从 JWT claims（`ClaimTypes.NameIdentifier` / `sub`）读取 teacherId，注入 periodic create 请求 body 传给 homework 服务
- **studentId 由前端传**：JWT 无 student_id claim，家长可有多学生，studentId 始终由前端 body/query 传递
- **homework 服务不配置 JWT 认证**：Program.cs 不调用 `AddRuoyuJwtBearer`、不调用 `UseAuthentication`/`UseAuthorization`、不设 `FallbackPolicy`；所有 `/api/admin/homework/*` 和 `/api/student/homework/*` 端点移除 `RequireAuthorization()`，由 BFF 做唯一鉴权边界
- **BFF 转发 path 含 `/api` 前缀**：BFF controller 调用 `HomeworkProxyService.ForwardAsync` 时，path 实参必须以 `api/` 开头（如 `api/homework`、`api/admin/homework/periodic`、`api/student/homework/{id}/calendar`），与 homework 服务注册的 `/api/*` 路由前缀匹配
