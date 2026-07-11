# Homework (Teacher Portal) — 详细需求规格 (SPEC)

## 功能概述

教师站点"作业本" tab 提供作业任务管理能力。教师可以：

1. 给学生（单个或多个）指派**通用作业**（一次性提交、可选截止日期）。
2. 给学生（单个或多个）指派**周期性打卡任务**（连续/窗口 N 天、每日上传图片、系统评分 + 教师评审）。

前端直接调 homework 服务的 HTTP API（`/api/homework` 系列），与现有 `/api/mistake/...` 调用模式一致。

## 内部 HTTP 端点（前端 → homework 服务）

| HTTP | 端点 | 说明 |
|------|------|------|
| POST | `/api/homework` | 创建通用作业（Normal）|
| POST | `/api/homework/periodic` | 创建周期性打卡任务（PeriodicCheckIn）|
| GET | `/api/homework/{id}/students-progress` | 查询打卡任务全部学生进度 |

## 数据契约

### CreateNormalHomeworkRequest（POST /api/homework）

```json
{
  "student_id": "uuid",
  "subject": 1,
  "title": "Unit 1-4 单词打卡",
  "deadline": "2026-07-20T23:59:59Z"
}
```

### CreatePeriodicTaskRequest（POST /api/homework/periodic）

```json
{
  "student_ids": ["uuid1", "uuid2"],
  "subject": 1,
  "title": "10天单词挑战",
  "period_mode": "window_grace",
  "period_days": 10,
  "window_days": 12,
  "start_date": "2026-07-15",
  "scoring_model": "completion_rate"
}
```

通用字段说明：

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| `student_id(s)` | string / string[] | 是 | 单学生 / 多学生通用；多学生批量创建（同任务配置每人一行 homework）|
| `subject` | int | 是 | 教师任教学科；仅 1 学科时自动填入不展示选择器 |
| `title` | string | 是 | 作业标题 |
| `deadline` | datetime? | 否 | 通用作业截止日期 |
| `period_mode` | string | 打卡必填 | `consecutive_days` / `window_grace` |
| `period_days` | int | 打卡必填 | 要求打卡天数（>= 1）|
| `window_days` | int | 打卡必填 | 窗口长度（>= period_days）|
| `start_date` | date | 打卡必填 | 任务生效日（窗口起算日）|
| `scoring_model` | string | 打卡必填 | `completion_rate`（默认）/ `daily_avg` / `manual` |

## 非功能需求

| NFR | 说明 |
|-----|------|
| NFR-01 | 图片上传不在本任务创建流程内；学生端的打卡提交走 /api/student/homework/{id}/daily-submit |
| NFR-02 | 学科选择器：教师仅 1 学科时不展示；多学科时必选 |
| NFR-03 | 无年级字段（作业模型已去掉 grade 列，见 homework 服务 database/tables/homework.md）|
| NFR-04 | 天数/窗口/日期/评分模式仅在"打卡任务"类型时展示（条件渲染）|
| NFR-05 | 多选学生后点"提交"，逐人显示创建结果（成功/失败 + homework_id）|
| NFR-06 | 错误响应走 homework 服务 HOMEWORK_* 错误码；前端 toast/message 展示文案 |

## 前端集成约束

1. **调用方式**：复用现有 `useAuth.ts` 的 `apiFetch`（proxy `/api → localhost:5004`），无需新增 composable。
2. **数据来源**：
   - 学生列表：`useAuth` 返回的 `students: Student[]`（字段: `id`, `name`, `isDefault`）
   - 教师任教学科：`useAuth` 返回的 `teacherSubjects: int[]`
   - 教师 ID：JWT claim（前端不直接读取，后端 homework.teacher_id 由网关解析）
3. **UI 模式**：在 `RecordList.vue` 的 `homework` tab 加一个 primary button "新建任务"，点击弹出 modal/drawer，沿用 `useModalManager` 模式。
4. **路由**：不新建路由，modal 内完成全部操作。

## 响应示例

### 成功（200）

```json
{ "success": true, "data": { "homework_ids": ["uuid1", "uuid2"] } }
```

### 失败（400）

```json
{ "success": false, "errorCode": "HOMEWORK_STUDENT_IDS_REQUIRED", "message": "请选择学生" }
```

## 错误码表

复用 homework 服务 02-SPEC §3：

| 场景 | errorCode | 前端处理 |
|------|-----------|---------|
| 未选学生 | `HOMEWORK_STUDENT_IDS_REQUIRED` | toast |
| 学科越界 | `HOMEWORK_INVALID_SUBJECT` | toast |
| 图片+备注同时为空 | `HOMEWORK_IMAGE_OR_COMMENT_REQUIRED` | toast |
| 打卡 period_days <= 0 | `HOMEWORK_INVALID_PERIOD_DAYS` | toast |
| 打卡 window_days < period_days | `HOMEWORK_INVALID_WINDOW_DAYS` | toast |
| 其他参数校验失败 | `HOMEWORK_VALIDATION_ERROR` | toast |
