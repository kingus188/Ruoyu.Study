# 上传记录管理 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
测试文件：`test/WebApi.Tests/UploadRecordControllerTests.cs`
测试基类：TestBase

## 已覆盖的单元测试

### UT-01 PendingList_WithValidStudentId_ReturnsList
- **Given** studentId 非空，Mock StudentLearning 返回记录
- **When** 调用 GET /api/pending/list?studentId=student-1
- **Then** 返回 200

### UT-02 PendingList_WithoutStudentId_ReturnsBadRequest
- **Given** studentId 为空
- **When** 调用 GET /api/pending/list
- **Then** 返回 400

### UT-03 UploadRecordList_WithValidStudentId_ReturnsList
- **Given** studentId 非空，Mock StudentLearning 返回空列表
- **When** 调用 GET /api/upload-record/list?studentId=student-1
- **Then** 返回 200

### UT-04 UploadRecordList_WithCategoryPending_ReturnsFilteredRecords
- **Given** category=pending，Mock 返回含 Pending/Processing/Completed/Failed 的混合记录
- **When** 调用 GET /api/upload-record/list?studentId=student-1&category=pending
- **Then** 返回 200，仅包含 Pending/Processing/Failed 记录，Completed 被过滤

### UT-05 GetUploadRecord_ExistingId_ReturnsDetail
- **Given** 记录存在
- **When** 调用 GET /api/upload-record/{id}?studentId=student-1
- **Then** 返回 200

### UT-06 GetUploadRecord_NonExistentId_ReturnsError
- **Given** 记录不存在，gRPC 抛出 NotFound
- **When** 调用 GET /api/upload-record/{id}?studentId=student-1
- **Then** 返回 200，包含"记录不存在"

### UT-07 DeleteUploadRecord_ExistingRecord_ReturnsSuccess
- **Given** 记录存在且未锁定
- **When** 调用 DELETE /api/upload-record/{id}?studentId=student-1
- **Then** 返回 200

### UT-08 DeleteUploadRecord_LockedRecord_ReturnsError
- **Given** gRPC 返回 Success=false
- **When** 调用 DELETE /api/upload-record/{id}?studentId=student-1
- **Then** 返回 200，包含"记录已锁定，无法删除"

### UT-09 DeleteUploadRecord_NonExistentId_ReturnsError
- **Given** gRPC 抛出 NotFound
- **When** 调用 DELETE /api/upload-record/{id}?studentId=student-1
- **Then** 返回 200，包含"记录不存在或无权操作"

### UT-10 DeleteImageFromRecord_ValidIndex_ReturnsSuccess
- **Given** 记录和图片索引存在
- **When** 调用 DELETE /api/upload-record/{id}/image/0?studentId=student-1
- **Then** 返回 200

### UT-11 AppendImages_ValidData_ReturnsSuccess
- **Given** 记录存在，partIds 格式合法，请求包含 studentId
- **When** 调用 POST /api/upload-record/{id}/append-images
- **Then** 返回 200

### UT-12 AppendImages_WithoutStudentId_ReturnsBadRequest
- **Given** studentId 为空
- **When** 调用 POST /api/upload-record/{id}/append-images
- **Then** 返回 400

### UT-13 AppendImages_InvalidPartId_ReturnsBadRequest
- **Given** partId 包含非字母数字字符（如 "../hack"）
- **When** 调用 POST /api/upload-record/{id}/append-images
- **Then** 返回 400

### UT-14 AppendImages_NonExistentRecord_ReturnsError
- **Given** gRPC 抛出 NotFound
- **When** 调用 POST /api/upload-record/{id}/append-images
- **Then** 返回 200，包含"记录不存在或无权操作"

### UT-15 PendingList_ServiceUnavailable_Returns502
- **Given** gRPC 抛出 Unavailable
- **When** 调用 GET /api/pending/list?studentId=student-1
- **Then** 返回 502

## Mock 配置要点

- 所有 gRPC mock Setup 必须使用 `It.IsAny<Metadata>()`, `It.IsAny<DateTime?>()`, `It.IsAny<CancellationToken>()` 作为后三个参数
- UploadRecordDto 的 Status 字段类型为 `UploadStatus` 枚举
- AppendImagesToRecordResponse 需要设置 `Record` 字段，否则 NullReferenceException
- category=pending 测试需 mock 返回混合状态记录，验证客户端过滤逻辑

## 遗漏的测试场景

- 删除最后一张图片时 recordDeleted=true
- 追加图片重复检测
