# Homework (User Portal) — 详细需求规格 (SPEC)

## 功能概述

学生站点"作业本" tab 提供以下 API 能力：

1. 按学生 ID 查询作业清单（分组 / 分页 / 过滤）
2. 查询单个作业详情
3. 提交普通作业
4. 获取打卡日历
5. 每日打卡签到

## 1. 接口规格

### 1.1 作业清单 — GET /api/homework

**身份**：Student

**Query Parameters**：

| 参数 | 类型 | 必填 | 说明 |
|------|------|------|------|
| `studentId` | Guid | 是 | 学生 ID（前端从 `useAuth.selectedStudent.id` 获取并传递；后端 `[FromQuery] string? studentId` 参数名 camelCase）|
| `subject` | int | 否 | 学科过滤（不过滤不传）|
| `status` | int | 否 | 状态过滤（0=全部 / 1=Pending / 2=Submitted / 3=Reviewed）|
| `page` | int | 否 | 默认 1 |
| `size` | int | 否 | 默认 20，最大 100 |

**成功响应 (200)**：

```json
{
  "success": true,
  "data": {
    "items": [
      {
        "id": "uuid",
        "studentId": "uuid",
        "subject": 1,
        "title": "Unit 1-4 单词",
        "status": 1,
        "deadline": "2026-07-20T23:59:59Z",
        "homeworkType": "Normal",
        "teacherId": "uuid",
        "createdAt": "...",
        "updatedAt": null,
        "detail": null
      }
    ],
    "pageMeta": { "page": 1, "size": 20, "totalCount": 42, "totalPages": 3 }
  }
}
```

**分组逻辑（前端）**：按 `status` 分为 3 组：
- Pending（橙色"待提交"）
- Submitted（蓝色"已提交待批阅"）
- Reviewed（绿色"已批阅"）

### 1.2 作业详情 — GET /api/homework/{id}

**身份**：Student

**Query Parameters**：

| 参数 | 类型 | 必填 | 说明 |
|------|------|------|------|
| `studentId` | Guid | 否 | 鉴权用；后端校验作业属于该学生 |

**成功响应 (200)**：

```json
{
  "success": true,
  "data": {
    "id": "uuid",
    "studentId": "uuid",
    "subject": 1,
    "title": "Unit 1-4 单词",
    "assignmentInstructions": "完成第 1—5 题并上传清晰照片",
    "gradingType": "Points",
    "maxScore": 150,
    "status": 1,
    "deadline": "2026-07-20T23:59:59Z",
    "homeworkType": "Normal",
    "teacherId": "uuid",
    "createdAt": "...",
    "updatedAt": "...",
    "detail": {
      "imagePaths": ["uploads/.../photo1.jpg"],
      "comments": "All done",
      "gradeValue": 138.5,
      "reviewComments": "步骤完整"
    }
  }
}
```

`assignmentInstructions` 适用于 Normal 和 PeriodicCheckIn。字段非空时，学生作业详情在提交内容和打卡日历之前显示“详情及要求”，并保留教师输入的换行；历史 Normal 数据可由详情内同名字段兼容读取。

Normal 详情在学生提交前显示批阅方式：`Percentage` 显示“正确率（0–100%）”，`Points` 显示满分，`CommentOnly` 显示“仅评语”。作业进入 `Reviewed` 后，学生看到当前 `gradeValue` 和评语；教师再次批阅后展示最新结果。历史作业按 `Points / 100` 解释，`gradeValue` 为空时兼容读取旧 `score`。

**错误响应 (404)**：

```json
{ "success": false, "errorCode": "HOMEWORK_NOT_FOUND", "message": "作业不存在或无权访问" }
```

### 1.3 提交普通作业 — POST /api/homework/{id}/submit

**身份**：Student

**Path Parameters**：

| 参数 | 类型 | 说明 |
|------|------|------|
| `id` | Guid | 作业 ID |

**Body**（后端 `SubmitHomeworkHttpRequest`，字段名 camelCase）：

```json
{
  "studentId": "uuid",
  "imagePaths": ["uploads/.../photo1.jpg", "uploads/.../photo2.jpg"],
  "comments": "已完成第一单元"
}
```

> 注：后端 DTO 无 `score` 字段（02-SPEC 早期版本曾列 `score: 0`，实际已移除）。

**校验规则**：
- `imagePaths` 与 `comments` 至少一个非空（`HOMEWORK_IMAGE_OR_COMMENT_REQUIRED`）
- 每次请求的新增 `imagePaths` 数组长度上限 9；与已有图片合并后，单个作业累计上限 30
- `studentId` 必填，且必须匹配作业所有者（后端校验）
- `Pending` 首次提交后更新为 `Submitted`；`Submitted` 和 `Reviewed` 可继续追加图片，追加后保持当前状态和已有批阅结果

**成功响应 (200)**：

```json
{ "success": true, "data": null }
```

### 1.4 打卡日历 — GET /api/student/homework/{id}/calendar

**身份**：Student

**Path Parameters**：

| 参数 | 类型 | 说明 |
|------|------|------|
| `id` | Guid | 打卡任务作业 ID |

**Query Parameters**：

| 参数 | 类型 | 必填 | 说明 |
|------|------|------|------|
| `studentId` | Guid | 是 | 学生 ID（后端 `GetCalendar(id, studentId)` 签名要求；前端从 `useAuth.selectedStudent.id` 获取）|

**成功响应 (200)**：原样透传 Homework 服务的 `CalendarViewModel`（camelCase，无信封）：

```json
{
  "requiredDays": 10,
  "windowStart": "2026-07-15",
  "windowEnd": "2026-07-24",
  "submissions": [
    {
      "date": "2026-07-15",
      "status": "submitted",
      "imageCount": 2,
      "imagePaths": ["uploads/homework_daily/xxx/a.jpg", "uploads/homework_daily/xxx/b.jpg"]
    },
    {
      "date": "2026-07-16",
      "status": "absent",
      "imageCount": 0,
      "imagePaths": []
    }
  ]
}
```

- `status` 仅 `submitted` / `absent` 两种。
- `imagePaths` 为当天已提交的图片路径，`absent` 的日期恒为空数组；前端用它渲染"查看当天打卡照片"，不再另外请求接口。

> 注：作业详情接口 `homeworkType = "PeriodicCheckIn"` 时前端主动调此接口；`Normal` 则不调。

### 1.5 每日打卡签到 — POST /api/student/homework/{id}/daily-submit

**身份**：Student

**Path Parameters**：

| 参数 | 类型 | 说明 |
|------|------|------|
| `id` | Guid | 打卡任务作业 ID |

**Body**（后端 `DailySubmitRequest`，字段名 camelCase）：

```json
{
  "studentId": "uuid",
  "subDate": "2026-07-15",
  "imagePaths": ["uploads/homework_daily/photo.jpg"]
}
```

> 注：后端 DTO 字段为 `SubDate`（序列化为 `subDate`），非 `date`；且无 `comments` 字段（02-SPEC 早期版本曾列 `comments`，实际 DTO 未实现）。

**校验规则**：
- `studentId` 必填（Guid）
- `subDate` 必须是严格的 `yyyy-MM-dd` 字符串；BFF 使用 invariant culture 校验并按相同格式转发
- `subDate` 格式错误或日期不存在返回 `HOMEWORK_INVALID_DATE`；null/非字符串返回 `HOMEWORK_INVALID_REQUEST`
- `imagePaths` 非空（至少一张图片）
- 幂等：同 `homework_id + student_id + subDate` 重复提交 → 后端覆盖

**成功响应 (200)**：

```json
{ "success: true, "data": { "submissionId": "uuid" } }
```

## 2. 错误码表

| errorCode | HTTP | 场景 |
|-----------|------|------|
| `HOMEWORK_STUDENT_IDS_REQUIRED` | 400 | 缺少学生 ID |
| `HOMEWORK_INVALID_SUBJECT` | 400 | subject 越界 |
| `HOMEWORK_IMAGE_OR_COMMENT_REQUIRED` | 400 | 提交时 image+备注同时为空 |
| `HOMEWORK_INVALID_PERIOD_DAYS` | 400 | periodDays <= 0 |
| `HOMEWORK_NOT_PERIODIC` | 400 | 打卡任务操作应用到普通作业 |
| `HOMEWORK_INVALID_DATE` | 400 | subDate 非严格 `yyyy-MM-dd` 或日期不存在 |
| `HOMEWORK_INVALID_REQUEST` | 400 | JSON 请求体格式无效或存在冲突的重复字段 |
| `HOMEWORK_INVALID_IMAGE_COUNT` | 400 | Normal 单次新增图片超过 9 张或作业累计超过 30 张 |
| `HOMEWORK_NOT_OWNER` | 403 | 非本人作业 |
| `HOMEWORK_FORBIDDEN` | 403 | 访问未关联学生 |
| `HOMEWORK_NOT_FOUND` | 404 | 作业不存在 |
| `HOMEWORK_VALIDATION_ERROR` | 400 | 其他参数校验失败 |
| `HOMEWORK_INTERNAL` | 500 | 服务内部错误 |

## 3. 非功能需求

| NFR | 描述 |
|-----|------|
| NFR-01 | 学生授权（PD-006 方案 A 已落地）：User Portal 从 JWT `NameIdentifier`/`sub` 获取 Account ID，通过 `IStudentInfoFetcher` 取得允许访问的 Student 集合，校验客户端选择的 `studentId` 属于该集合。通过后再向 Homework 注入经过验证的 `studentId`。客户端 `studentId` 只是"选择目标"，不能作为身份权威。访问未关联 Student 返回 403 `HOMEWORK_FORBIDDEN`。 |
| NFR-01b | JSON 大小写重复字段防绕过：BFF 不修改/转发原始 JsonObject，而是解析为规范 DTO 后重新构造全新 outbound JSON。outbound 中每个逻辑字段只出现一次（统一 camelCase）。同一逻辑字段以多种大小写形式出现且值冲突时返回 400 `HOMEWORK_INVALID_REQUEST`。无效 JSON、字段类型错误、空 body 稳定返回 400，不抛成 500。 |
| NFR-01c | query 参数保留：`BuildVerifiedQuery` 从原始 `Request.Query` 构建新 query，移除所有大小写形式的 studentId，注入唯一的 verifiedStudentId，保留其他合法参数（subject/status/page/size 及多值参数）并正确 URL encode，不透传未验证值。 |
| NFR-02 | 图片上传复用 BFF → Student `StageImage` → SeaweedFS 流程，仅传路径引用；公网 `/oss/` 只用于预签名读取 |
| NFR-03 | 日历每日格子 hover 显示缩略图 + 打分（如有）|
| NFR-04 | DailySubmit 幂等由后端保障；前端 submit 按钮 loading 态防重复 |
| NFR-05 | 响应解析兼容 envelope 和裸数组两种格式（日历接口返回裸数组）|

## 4. 删除清单（旧 homework 代码）

| 文件 | 删除内容 |
|------|---------|
| `RecordCard.vue` | L148（`homework: 'homework-task'`）、L178（`if(record.type === 'homework')`）、L189-190（`homeworkInfo?.teacherComment`）、L316（`.card-task-icon.homework-task`）、L415（`.status-tag.homework`）|
| `RecordDetail.vue` | L142-157（`<div v-if="displayRecord.homework-info">` 整个 homework-detail section）|
| `RecordList.vue` | `categoryFilters` 中的 homework 项、`loadHomeworkRecords` 函数、homework-related switch/if 分支 |
| `types/index.ts` | `RecordItem.homeworkInfo` 字段（L58-60）|
| `styles` / `global.css` | `.card-task-icon.homework-task`、`.status-tag.homework` CSS 类 |

## 5. 数据来源

- **列表源**：homework + homework_detail 表（PostgreSQL）
- **图片源**：SeaweedFS via S3OssService，路径 `uploads/`（Normal 提交）或 `uploads/homework_daily/{homework_id}/{student_id}/{date}`（打卡）
- **日历源**：homework_daily_submission 表聚合

## 6. 前后端契约对齐

| 服务 | 前端路径 | 后端注册路径 | 验证 |
|------|---------|------------|------|
| 清单 | `GET /api/homework?...` | `MapGroup("/api/homework").MapGet("/", ListAsync)` | ✅ |
| 详情 | `GET /api/homework/{id}` | `MapGroup("/api/homework").MapGet("/{id:guid}", GetAsync)` | ✅ |
| 提交 | `POST /api/homework/{id}/submit` | `MapGroup("/api/homework").MapPost("/{id:guid}/submit", SubmitAsync)` | ✅ |
| 日历 | `GET /api/student/homework/{id}/calendar` | `MapGroup("/api/student/homework").MapGet("/{id:guid}/calendar", GetCalendar)` | ✅ |
| 签到 | `POST /api/student/homework/{id}/daily-submit` | `MapGroup("/api/student/homework").MapPost("/{id:guid}/daily-submit", DailySubmit)` | ✅ |
