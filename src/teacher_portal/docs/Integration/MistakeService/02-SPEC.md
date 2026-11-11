# Mistake Service 集成 — 详细规格

## GetPendingReviewUploads (gRPC)

- **请求**：subjects[] (int)
- **响应**：uploads[] (sourceUploadId, studentId, subject, grade, pendingCount)
- **失败**：502 Bad Gateway

## GetMistakeItemsByUpload (gRPC)

- **请求**：sourceUploadId (string)
- **响应**：items[] (id, studentId, subject, grade, reviewStatus, type, sourceRegions[], createdAt)
- **失败**：502 Bad Gateway

## GetMistakeItem (gRPC)

- **请求**：id (string)
- **响应**：MistakeItemDto
- **失败**：502 Bad Gateway

## GetMistakeItemList (gRPC)

- **请求**：studentId (string), reviewStatus (int), subject (int), grade (int), page (int), size (int)
- **响应**：MistakeItemPageResult (items[], pageMeta.totalCount)
- **失败**：502 Bad Gateway
- **说明**：支持分页查询，参考 userportal 实现方式，使用 gRPC 原生分页

## ReviewMistakeItem (gRPC)

- **请求**：id, reviewStatus (2=确认/3=退回), reviewerId, reviewComment, subject, grade
- **响应**：success, sourceUploadId, studentId, removedImagePaths[]
- **失败**：记录为失败 ID，继续处理

## DeleteMistakeItem (gRPC)

- **请求**：id (string)
- **响应**：success (bool)
- **失败**：502 Bad Gateway

## AddMistakeItem (gRPC)

- **请求**：studentId, subject, grade, sourceUploadId, sourceRegions[]
- **响应**：success, id
- **失败**：502 Bad Gateway

## CompleteUploadReview (gRPC)

- **请求**：sourceUploadId, reviewerId
- **响应**：success, studentId, removedImagePaths[]
- **失败**：502 Bad Gateway

## ReanalyzeMistakeItem (gRPC, 异步 Job)

- **请求**：id (string), reviewerId (string), studentId (string), teacherDescription (string, optional)
- **响应**：success (bool), errorMessage (string), **jobId (string)**
- **说明（重要变化）**：
  - 本版本改造为**异步任务模型**：本 RPC **不再**同步调 VL；仅做校验 + 写库 + 返回 jobId
  - VL 调用由 Mistake 服务侧 `ReanalyzeJobHostedService` 后台调度（全局并发=2）
  - 结果通过 `GetReanalyzeJobs` / `GetActiveReanalyzeJobs` 查询
- **BFF 科目权限检查**（与 ReviewItem 一致）：
  - 从 JWT 提取 `reviewerId`，查询教师分配的科目列表
  - 教师无科目 → `200 { success: false, message: "教师未分配科目" }`
  - 获取错题的 `subject`，教师无该科目权限 → `200 { success: false, message: "您没有该科目的操作权限" }`
  - 权限检查时错题不存在 → `404 Not Found`
- **失败**：
  - 错题不存在 → `NotFound` 错误
  - 状态非 PendingReview/Confirmed → `FailedPrecondition` 错误
  - 错题无图片 → `FailedPrecondition` 错误
  - id 格式无效 / 为空 → `InvalidArgument` 错误
  - 缺少 studentId → `400 Bad Request`
- **业务约束**：
  - 仅教师可调用（管理端不提供此功能；原 Ruoyu.Admin `api/admin/*` 路由已随其停用删除）
  - 不修改 `ReviewStatus`（不重置审核流程）
  - 不修改 `subject` / `grade` / `source_regions`
  - 写 ProcessLog（Action=Reanalyzed=7），details JSON 必含 `job_id`
  - 详见 [Mistake 服务侧 ReanalyzeMistakeItem 文档](../../../../services/ruoyu.mistake/docs/modules/MistakeReview/ReanalyzeMistakeItem/README.md)

## GetReanalyzeJobs (gRPC, 批量状态查询)

- **请求**：jobIds[] (string, 1-100 个)
- **响应**：success (bool), errorMessage (string), jobs[] (ReanalyzeJobDto)
- **ReanalyzeJobDto 字段**：
  - jobId, itemId, studentId, status (Pending/Running/Completed/Failed)
  - newRootCause, errorMessage, createdAt, startedAt, completedAt, vlDurationMs
- **鉴权**：仅返回 `ReviewerId == 调用方 JWT.sub` 的 Job（其他教师的 Job 静默过滤）
- **失败**：502 Bad Gateway

## GetActiveReanalyzeJobs (gRPC, 教师活跃 Job)

- **请求**：无参数
- **响应**：success (bool), errorMessage (string), jobs[] (ReanalyzeJobDto)
- **说明**：返回当前教师所有 `Status ∈ {Pending, Running}` 的 Job（用于页面刷新后恢复角标）
- **失败**：502 Bad Gateway

## 前端需求规格

### 科目选择

- **需求**：跨学科老师查询学生错题时，只需要选择某个学科查询，而不是同时查询多个学科
- **实现**：前端科目选择改为单选，而不是多选
- **理由**：跨学科老师不需要同时查看多个学科的错题，单选更简洁

### 分页查询

- **需求**：支持查询所有记录，而不是只显示前10条
- **实现**：
  - 后端参考 userportal 的实现方式，使用 gRPC 原生分页功能
  - 前端增加每页显示数量选项（10/20/50）
  - 前端显示分页控件，支持翻页
- **理由**：原实现只显示前10条，无法查看所有记录
