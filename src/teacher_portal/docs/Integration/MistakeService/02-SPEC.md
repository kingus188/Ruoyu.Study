# Mistake Service 集成 — 详细规格

## GetPendingReviewUploads (HTTP)

- **请求**：subjects[] (int)
- **响应**：uploads[] (sourceUploadId, studentId, subject, grade, pendingCount)
- **失败**：502 Bad Gateway

## GetMistakeItem (HTTP)

- **请求**：id (string)
- **响应**：MistakeItemDto
- **失败**：502 Bad Gateway

## GetMistakeItemList (HTTP)

- **请求**：studentId (string), reviewStatus (int), subject (int), grade (int), page (int), size (int)
- **响应**：MistakeItemPageResult (items[], pageMeta.totalCount)
- **失败**：502 Bad Gateway
- **说明**：支持分页查询，参考 userportal 实现方式，分页参数与共享 HTTP 合同一致

## 已移除：旧版根因重分析

`ReanalyzeMistakeItem`、`GetReanalyzeJobs` 与 `GetActiveReanalyzeJobs` 对应的 Emenda 端点已在 Emenda #23 删除；Teacher Portal 的 `/api/mistake/{id}/reanalyze`、`reanalyze/jobs`、`reanalyze/active-jobs` 与前端轮询也已于 2026-11-30 移除。按整次上传提示重新分析见 [Emenda 工作区](../../../../ruoyu.common/docs/bff-shared/EmendaExtraction.md)。

## 前端需求规格

### 科目选择

- **需求**：跨学科老师查询学生错题时，只需要选择某个学科查询，而不是同时查询多个学科
- **实现**：前端科目选择改为单选，而不是多选
- **理由**：跨学科老师不需要同时查看多个学科的错题，单选更简洁

### 分页查询

- **需求**：支持查询所有记录，而不是只显示前10条
- **实现**：
  - 后端参考 userportal 的实现方式，分页参数与共享 HTTP 合同一致功能
  - 前端增加每页显示数量选项（10/20/50）
  - 前端显示分页控件，支持翻页
- **理由**：原实现只显示前10条，无法查看所有记录
