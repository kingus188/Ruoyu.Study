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

### UT-04 GetUploadRecord_ExistingId_ReturnsDetail

- **Given** 记录存在
- **When** 调用 GET /api/upload-record/{id}?studentId=student-1
- **Then** 返回 200

### UT-05 DeleteUploadRecord_ExistingRecord_ReturnsSuccess

- **Given** 记录存在且未锁定
- **When** 调用 DELETE /api/upload-record/{id}?studentId=student-1
- **Then** 返回 200

### UT-06 DeleteImageFromRecord_ValidIndex_ReturnsSuccess

- **Given** 记录和图片索引存在
- **When** 调用 DELETE /api/upload-record/{id}/image/0?studentId=student-1
- **Then** 返回 200

### UT-07 AppendImages_ValidData_ReturnsSuccess

- **Given** 记录存在，partIds 格式合法，请求包含 studentId
- **When** 调用 POST /api/upload-record/{id}/append-images
- **Then** 返回 200

## Mock 配置要点

- 所有 gRPC mock Setup 必须使用 `It.IsAny<Metadata>()`, `It.IsAny<DateTime?>()`, `It.IsAny<CancellationToken>()` 作为后三个参数
- UploadRecordDto 的 Status 字段类型为 `UploadStatus` 枚举（非 `UploadStatus.Xxx` 前缀风格）
- AppendImagesToRecordResponse 需要设置 `Record` 字段（类型 `UploadRecordDto`），否则控制器访问 `grpcResponse.Record.ImagePaths` 时会 NullReferenceException
- AppendImages 请求体必须包含 `studentId` 字段，否则返回 400

## 遗漏的测试场景

- category=pending 合并查询（3 次 gRPC 调用合并）
- 记录锁定时删除返回错误
- 删除最后一张图片时 recordDeleted=true
- 追加图片重复检测
- gRPC 调用失败返回 502
- partId 格式非法（含特殊字符）
