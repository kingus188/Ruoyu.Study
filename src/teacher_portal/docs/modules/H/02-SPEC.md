# Homework (Teacher Portal) — 详细需求规格 (SPEC)

## 功能概述

教师站点"作业本" tab 提供作业任务管理能力。教师可以：

1. 给学生（单个或多个）指派**通用作业**（一次性提交、可选截止日期），并确定学生提交前可见的批阅方式：正确率、分数制或仅评语。
2. 给学生（单个或多个）指派**周期性打卡任务**（连续/窗口 N 天、每日上传图片、系统评分 + 教师评审）。
3. 布置两类任务时填写可选的“详情及要求”，学生提交前后均可在任务详情中查看。
4. 查看打卡任务的学生进度，并**逐个学生查看其每日提交的打卡照片**（只读）。
5. 按当前选中学生查看全部任务；共同管辖该学生的教师对任务拥有相同权限，包括查看、批阅、图片勾画批注、编辑、删除和流程记录读取。任务创建教师仅作为审计信息，不参与授权。

前端直接调 homework 服务的 HTTP API（`/api/homework` 系列），与现有 `/api/mistake/...` 调用模式一致。

## 内部 HTTP 端点（前端 → BFF → homework 服务）

| HTTP | 端点 | 说明 |
|------|------|------|
| POST | `/api/homework` | 创建通用作业（Normal）|
| GET | `/api/homework?studentId=` | 当前学生的统一任务列表（BFF 校验教师管辖关系；不按创建教师过滤）|
| GET | `/api/homework/{id}` | 查询 Normal 详情；管辖学生校验通过后返回 `canManage=true`、`canReview=true`，与创建者无关 |
| POST | `/api/homework/{id}/review` | 批阅 Normal；BFF 按任务所属学生校验管辖关系并注入当前 reviewerId，不校验任务创建者 |
| POST | `/api/homework/{id}/annotations` | 保存图片勾画批注；按任务所属学生校验管辖关系并注入实际 teacherId，不校验任务创建者 |
| GET | `/api/homework/{id}/annotation-source` | 读取批改原图；按任务所属学生校验管辖关系，不校验任务创建者 |
| PUT/DELETE | `/api/homework/{id}` | 修改/删除 Normal；按任务所属学生校验管辖关系，不校验任务创建者 |
| POST | `/api/admin/homework/periodic` | 创建周期性打卡任务（PeriodicCheckIn，BFF 注入 teacherId，校验教师身份/学科/学生归属）|
| GET | `/api/admin/homework/{id}/students-progress?studentId=` | 查询当前管辖学生的打卡进度（BFF 校验并注入 canonical studentId）|
| GET | `/api/admin/homework/teacher/periodic-tasks` | 当前教师打卡任务列表（BFF 注入 teacherId，前端不传）|
| GET | `/api/admin/homework/{id}/student-calendar?studentId=` | 查看单个学生的打卡日历（含每日图片路径，供教师查看打卡照片）|

## 数据契约

### CreateNormalHomeworkRequest（POST /api/homework）

```json
{
  "student_id": "uuid",
  "subject": 1,
  "title": "Unit 1-4 单词打卡",
  "assignmentInstructions": "完成第 1—5 题并上传清晰照片",
  "gradingType": "Points",
  "maxScore": 150,
  "deadline": "2026-07-20T23:59:59Z"
}
```

### CreatePeriodicTaskRequest（POST /api/homework/periodic）

```json
{
  "studentIds": ["uuid1", "uuid2"],
  "subject": 1,
  "title": "10天单词挑战",
  "assignmentInstructions": "每天完成一页练习并上传照片",
  "periodDays": 10,
  "startDate": "2026-07-15"
}
```

> **teacherId 注入**：`teacherId` 只能由 BFF 从 JWT claims 注入，客户端不传。

通用字段说明：

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| `studentIds` | string[] | 是 | BFF 替换为 Student 服务 canonical ID，大小写不敏感去重并保留首次出现顺序；每名学生一行 homework |
| `subject` | int | 是 | 教师任教学科；仅 1 学科时自动填入不展示选择器 |
| `title` | string | 是 | 作业标题 |
| `assignmentInstructions` | string | 否 | 通用作业和打卡任务共用的详情及要求；去除首尾空白后最多 2000 字符，学生在作业详情中可见 |
| `gradingType` | string | 通用作业必填 | `Percentage` / `Points` / `CommentOnly`；默认界面选择 `Points` |
| `maxScore` | decimal | 分数制必填 | 满分 0.01–10000，最多两位小数；默认 100 |
| `deadline` | ISO 8601 string | 通用作业可选 | UI 只选择日期；前端按浏览器本地时区转换为所选日期当天 `23:59:59.999` 后提交 |
| `periodDays` | int | 打卡必填 | 要求打卡天数（>= 1）|
| `startDate` | string | 打卡必填 | 严格 `yyyy-MM-dd`；BFF 以 invariant culture 校验并按相同格式转发 |

### 教师统一任务列表项（GET /api/homework?studentId=）

通用作业与打卡任务都返回 `title`、`subject`、`createdAt` 和 `homeworkType`。列表项额外返回可空的 `thumbnailImagePath`：

- Normal：取该任务 `detail.imagePaths` 中第一张有效图片。
- PeriodicCheckIn：取当前学生最早有图的 Daily Submission 中第一张有效图片。
- 任务不要求上传图片或尚未上传时返回 `null`；前端不渲染图片占位区域。

前端使用枚举选项把 `subject` 转成学科名称，禁止直接显示数字枚举值。两类任务使用相同的任务标题结构；点击任务缩略图与点击卡片一致，进入通用作业详情或打卡进度详情。

Normal 详情一次只渲染当前选中的一张 `size=medium` 图片。多图提交通过前后切换和缩略图条更新当前索引；点击当前图片进入原图批阅，并以该索引初始化编辑器。详情页不平铺图片，也不渲染逐图“在线批改”按钮。

Normal 批阅表单按任务方案动态显示：正确率为 0–100%，分数制为 0–任务满分，仅评语不显示数值输入。数值最多两位小数。`Submitted` 显示“完成批阅”，`Reviewed` 继续开放同一表单并显示“更新批阅”。

## 非功能需求

| NFR | 说明 |
|-----|------|
| NFR-01 | 图片上传不在本任务创建流程内；学生端的打卡提交走 /api/student/homework/{id}/daily-submit |
| NFR-02 | 学科选择器：教师仅 1 学科时不展示，作业列表不做隐式学科过滤；多学科时可主动筛选 |
| NFR-03 | 无年级字段（作业模型已去掉 grade 列，见 homework 服务 database/tables/homework.md）|
| NFR-04 | 批阅方式仅在通用作业时展示；天数和开始日期仅在打卡任务时展示（条件渲染）|
| NFR-05 | 多选学生后点"提交"，逐人显示创建结果（成功/失败 + homework_id）|
| NFR-06 | 错误响应走 homework 服务 HOMEWORK_* 错误码；前端 toast/message 展示文案 |
| NFR-07 | startDate 格式错误或日期不存在返回 `HOMEWORK_INVALID_DATE`；null/非字符串返回 `HOMEWORK_INVALID_REQUEST` |
| NFR-08 | 新建任务 Drawer 使用稳定的响应式宽高，类型切换不改变外框尺寸；溢出内容在 Drawer 内滚动 |
| NFR-09 | “详情及要求”为两类任务共用的多行可选输入，前端限制 2000 字符，BFF 规范化字段名后转发，Homework 服务执行最终长度校验 |

## 前端集成约束

1. **调用方式**：复用现有 `useAuth.ts` 的 `apiFetch`（proxy `/api → localhost:5004`），无需新增 composable。
2. **数据来源**：
   - 学生列表：`useAuth` 返回的 `students: Student[]`（字段: `id`, `name`, `isDefault`）
   - 教师任教学科：`useAuth` 返回的 `teacherSubjects: int[]`
   - 教师 ID：JWT claim（前端不直接读取，BFF 从 claims 解析；创建和写操作使用 teacherId，读取按经校验的 studentId 授权）
3. **UI 模式**：在 `RecordList.vue` 的 `homework` tab 加一个 primary button "新建任务"，点击弹出 modal/drawer，沿用 `useModalManager` 模式。
4. **路由**：不新建路由，modal 内完成全部操作。
5. **教师作业本列表**：使用 `/api/admin/homework/teacher/periodic-tasks`（BFF 注入 teacherId），不再使用按 studentId 过滤的 `/api/homework`（避免教师刷新后为空）。
6. **卡片点击**：点击 PeriodicCheckIn 任务卡片应打开 `TaskProgressModal` 查看学生进度。
7. **查看打卡照片**：点击打卡任务卡片打开 `TaskProgressModal`，**直接展示日历**（默认选中第一名学生），点有照片的日期弹出 `ImagePreview` 大图预览。日历由 `StudentCheckInCalendar` 渲染，格子与学生端 `CalendarGrid` 同构（周一起始、占位对齐、角标为当天图片数），但教师视角**只有有照片的日期可点**，不提供"今日签到"等写操作。
8. **多学生切换**：批次含多名学生时，日历上方展示一排学生 chip（姓名 + 完成率，横向滚动），点击切换；**单学生任务不渲染该切换条**，避免多一层无意义的选择。教师从卡片到看图固定两次点击（任务 → 日期）。

## 响应示例

### CreatePeriodic 成功（200）

```json
{ "success": true, "data": { "homework_ids": ["uuid1", "uuid2"] } }
```

### GetTeacherPeriodicTasks 成功（200）

一个批次 = 一次教师指派请求（一个 `batch_id`），而不是"一名学生 = 一个列表项"。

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

### GetStudentCalendar 成功（200）

响应与学生端打卡日历同构（无信封）：

```json
{
  "requiredDays": 10,
  "windowStart": "2026-07-15",
  "windowEnd": "2026-07-24",
  "submissions": [
    { "date": "2026-07-15", "status": "submitted", "imageCount": 2, "imagePaths": ["uploads/homework_daily/a.jpg", "uploads/homework_daily/b.jpg"] },
    { "date": "2026-07-16", "status": "absent", "imageCount": 0, "imagePaths": [] }
  ]
}
```

- `{id}` 传批次的 `representativeHomeworkId`（与 students-progress 相同），homework 服务在批次内定位该学生自己那行作业。
- `teacherId` 由 BFF 从 JWT claims 注入；`studentId` 由前端传，BFF 先用 `IStudentInfoFetcher` 校验该学生属于当前教师管辖范围，再把 canonical ID 注入 query。未管辖返回 403 且不转发。
- 前端把 `imagePaths` 拼成 `/api/image?path=...&size=full|medium` 交给 `ImagePreview`；该端点由 `MistakeUploadBff.Shared/ImageUploadController` 提供，教师门户已具备，无需新增取图链路。

### 失败（400）

```json
{ "success": false, "errorCode": "HOMEWORK_STUDENT_IDS_REQUIRED", "message": "请选择学生" }
```

### JSON 大小写重复字段冲突（400）

```json
{ "success": false, "errorCode": "HOMEWORK_INVALID_REQUEST", "message": "请求体格式无效或存在冲突的重复字段" }
```

## 错误码表

复用 homework 服务 02-SPEC §3：

| 场景 | errorCode | 前端处理 |
|------|-----------|---------|
| 未选学生 | `HOMEWORK_STUDENT_IDS_REQUIRED` | toast |
| 学科越界 | `HOMEWORK_INVALID_SUBJECT` | toast |
| 打卡 period_days <= 0 | `HOMEWORK_INVALID_PERIOD_DAYS` | toast |
| startDate 非严格 `yyyy-MM-dd` 或日期不存在 | `HOMEWORK_INVALID_DATE` | toast |
| JSON 请求体格式无效或存在冲突的重复字段 | `HOMEWORK_INVALID_REQUEST` | toast |
| 其他参数校验失败 | `HOMEWORK_VALIDATION_ERROR` | toast |
