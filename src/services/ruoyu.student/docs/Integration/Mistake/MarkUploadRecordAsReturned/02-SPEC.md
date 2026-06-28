# MarkUploadRecordAsReturned — 详细需求规格

## 功能概述

本功能点定义 `ruoyu.mistake` 如何在审核后将上传记录标记为 Returned 状态。这是错题审核退回时 student 侧的状态同步机制。

## 功能要求

- FR-01：mistake 必须通过 gRPC 调用 student 的 `MarkUploadRecordAsReturned`
- FR-02：请求必须包含 `recordId`、`studentId`、`comments`，可选包含 `return_reason`
- FR-03：student 必须通过 `GetByIdAndStudentIdAsync(id, studentId)` 校验归属关系，防止越权
- FR-04：记录状态为 Processing 时，student 必须拒绝操作，返回 `success = false`
- FR-05：成功时将记录状态设为 Returned，更新 comments、return_reason（若提供）和 UpdatedAt
- FR-06：记录不存在时返回 `success = false`

## 验收标准

- AC-FR-01：调用后记录状态变为 Returned
- AC-FR-02：comments 被正确更新；若请求提供 return_reason，return_reason 字段同步更新
- AC-FR-03：错误的 studentId 不会误操作其他学生的记录
- AC-FR-04：Processing 状态的记录被拒绝

## 非功能要求

- 安全：校验 studentId 归属，防止越权
- 可观测性：日志应包含 recordId、studentId，便于追踪
- 兼容性：RPC 响应语义稳定；`return_reason` 字段为可选，旧调用方不传时 return_reason 保持原值（NULL）
