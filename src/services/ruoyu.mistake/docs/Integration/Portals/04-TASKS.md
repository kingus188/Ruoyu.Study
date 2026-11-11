# Mistake 与 Portals 集成 — 任务清单

## teacher_portal 集成

### HTTP 客户端注册
- [ ] 配置 `MistakeService:Url` = `http://localhost:5007`
- [ ] 注册 `IMistakeHttpClient` 到 DI（AddMistakeHttpClient）
- [ ] 注册 `TeacherDbService` 到 DI

### MistakeController
- [ ] GET /api/mistake/pending-reviews — 待审核上传记录列表
- [ ] GET /api/mistake/review-detail/{sourceUploadId} — 审核详情
- [ ] POST /api/mistake/review-item — 审核单条
- [ ] POST /api/mistake/batch-review — 批量审核
- [ ] GET /api/mistake/{id} — 错题详情
- [ ] POST /api/mistake/{id}/return — 退回错题
- [ ] POST /api/mistake/add-item — 手动添加
- [ ] POST /api/mistake/complete-review — 完成审核
- [ ] GET /api/mistake/list — 错题列表
- [ ] GET /api/mistake/pending-items — 待审核条目

### 权限过滤
- [ ] 实现 GetTeacherSubjects() 方法（从 JWT 获取 userId → TeacherDbService.GetSubjectsByUserId）
- [ ] pending-reviews 接口学科过滤
- [ ] pending-items 接口学科过滤
- [ ] list 接口学科过滤（内存过滤 + 分页）

### 退回后清理
- [ ] 单条审核退回 → DeleteMistakeItem → 检查剩余 → MarkUploadRecordAsReturned
- [ ] 批量审核退回 → 同上逻辑
- [ ] 退回错题 → DeleteMistakeItem → MarkUploadRecordAsReturned

### 确认后自动完成审核
- [ ] 单条审核确认 → 检查是否全部审核完成 → CompleteUploadReview → DeleteUploadRecordAfterReview
- [ ] 批量审核确认 → 收集 sourceUploadIds → 统一检查每个上传记录 → CompleteUploadReview → DeleteUploadRecordAfterReview
- [ ] 手动完成审核 → CompleteUploadReview → DeleteUploadRecordAfterReview

## user_portal 集成

### HTTP 客户端注册
- [ ] 配置 `MistakeService:Url` = `http://localhost:5007`
- [ ] 注册 `IMistakeHttpClient` 到 DI（AddMistakeHttpClient）

### MistakeController
- [ ] GET /api/mistake/list — 学生错题列表（ReviewStatus=Confirmed）
- [ ] GET /api/mistake/{id} — 错题详情
- [ ] DELETE /api/mistake/{id} — 删除错题（仅非 Confirmed）

### 权限控制
- [ ] studentId 必填校验
- [ ] ReviewStatus 固定为 Confirmed
- [ ] 删除时校验状态（Confirmed 不允许删除）

## 通用

### 错误处理
- [ ] HTTP 调用异常映射为 HTTP 状态码
- [ ] 统一错误响应格式
- [ ] 日志记录规范

### 配置
- [ ] 各 Portal 的 HTTP 地址配置
- [ ] 分页参数默认值与上限配置
