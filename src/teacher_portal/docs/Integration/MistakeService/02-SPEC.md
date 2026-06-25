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

- **请求**：id, reviewStatus (2=确认/3=驳回), reviewerId, reviewComment, subject, grade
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

## ReanalyzeMistakeItem (gRPC)

- **请求**：id (string), reviewerId (string), teacherDescription (string, optional)
- **响应**：success (bool), errorMessage (string), item (MistakeItemDto)
- **失败**：
  - 错题不存在 → `NotFound` 错误
  - 状态非 PendingReview/Confirmed → 业务错误（`success=false`）
  - VL 失败 → `Internal` 错误
- **说明**：
  - 仅教师可调用；admin_portal **不**实现此端点
  - 不修改 `ReviewStatus`（不重置审核流程）
  - 写 ProcessLog（Action=Reanalyzed=7）
  - 详见 [Mistake 服务侧 ReanalyzeMistakeItem 文档](../../../../services/ruoyu.mistake/docs/modules/MistakeReview/ReanalyzeMistakeItem/02-SPEC.md)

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
