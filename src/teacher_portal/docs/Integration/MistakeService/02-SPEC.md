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

- **请求**：studentId (string), reviewStatus (int)
- **响应**：MistakeItemPageResult (items[], total)
- **失败**：502 Bad Gateway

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
