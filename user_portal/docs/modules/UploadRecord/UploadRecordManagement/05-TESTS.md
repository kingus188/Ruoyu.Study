# 上传记录管理 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
现有测试文件：**不存在**（UploadRecordControllerTests.cs 未创建）
测试基类：TestBase

## 当前无测试覆盖

UploadRecordController 目前没有任何单元测试。以下为建议的测试用例。

## 建议的单元测试 — Given-When-Then 格式

### UT-01 PendingList_WithValidStudentId_ReturnsList

- **Given** studentId 非空，Mock StudentLearning 返回记录
- **When** 调用 GET /api/pending/list?studentId=student-1
- **Then** 返回 200，Success=true，Data 按状态排序

### UT-02 PendingList_WithoutStudentId_ReturnsBadRequest

- **Given** studentId 为空
- **When** 调用 GET /api/pending/list
- **Then** 返回 400

### UT-03 UploadRecordList_WithCategoryPending_ReturnsFilteredRecords

- **Given** category=pending
- **When** 调用 GET /api/upload-record/list?studentId=student-1&category=pending
- **Then** 合并 pending/processing/failed 状态的记录

### UT-04 GetUploadRecord_ExistingId_ReturnsDetail

- **Given** 记录存在
- **When** 调用 GET /api/upload-record/{id}?studentId=student-1
- **Then** 返回 200，Success=true

### UT-05 DeleteUploadRecord_ExistingRecord_ReturnsSuccess

- **Given** 记录存在且未锁定
- **When** 调用 DELETE /api/upload-record/{id}?studentId=student-1
- **Then** 返回 200，Success=true

### UT-06 DeleteImageFromRecord_ValidIndex_ReturnsSuccess

- **Given** 记录和图片索引存在
- **When** 调用 DELETE /api/upload-record/{id}/image/0?studentId=student-1
- **Then** 返回 200，success=true

### UT-07 AppendImages_ValidData_ReturnsSuccess

- **Given** 记录存在，partIds 格式合法
- **When** 调用 POST /api/upload-record/{id}/append-images
- **Then** 返回 200，Success=true

## 遗漏的测试场景

- 所有上述场景均未覆盖，需要创建 UploadRecordControllerTests.cs
- 记录锁定时删除返回错误的场景
- 删除最后一张图片时 recordDeleted=true 的场景
- 追加图片重复检测的场景
- gRPC 调用失败返回 502 的场景
