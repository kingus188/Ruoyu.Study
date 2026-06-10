# Student Service 集成 — 详细规格

## GetStudentsByIdentityAccountId (gRPC)

- **请求**：identityAccountId (string)
- **响应**：students[] (id, name, grade, isDefault)
- **失败**：降级，返回空列表

## SetDefaultStudent (gRPC)

- **请求**：studentId (string), identityAccountId (string)
- **响应**：success (bool)
- **失败**：返回 502 Bad Gateway

## MarkUploadRecordAsReturned (gRPC)

- **请求**：recordId (string), studentId (string)
- **响应**：success (bool)
- **失败**：仅记录 Warning，不阻塞

## RemoveImagesFromRecord (gRPC)

- **请求**：recordId (string), studentId (string), imagePaths[]
- **响应**：success (bool)
- **失败**：仅记录 Warning，不阻塞

## DeleteUploadRecordAfterReview (gRPC)

- **请求**：recordId (string), studentId (string)
- **响应**：success (bool)
- **失败**：仅记录 Warning，不阻塞
