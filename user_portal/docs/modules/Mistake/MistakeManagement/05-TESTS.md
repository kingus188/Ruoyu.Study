# 错题管理 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
测试文件：`test/WebApi.Tests/MistakeControllerTests.cs`
测试基类：TestBase

## 已覆盖的单元测试

### UT-01 MistakeList_WithValidStudentId_ReturnsList

- **Given** studentId 非空，Mock MistakeGrpcService 返回分页数据
- **When** 调用 GET /api/mistake/list?studentId=student-1
- **Then** 返回 200

### UT-02 MistakeList_WithoutStudentId_ReturnsBadRequest

- **Given** studentId 为空
- **When** 调用 GET /api/mistake/list
- **Then** 返回 400

### UT-03 MistakeList_ServiceUnavailable_Returns502

- **Given** MistakeGrpcService 抛出 RpcException(Unavailable)
- **When** 调用 GET /api/mistake/list?studentId=student-1
- **Then** 返回 502

### UT-04 GetMistake_ExistingId_ReturnsDetail

- **Given** 错题 ID 存在，Mock 返回详情
- **When** 调用 GET /api/mistake/{id}
- **Then** 返回 200

### UT-05 GetMistake_NonExistentId_ReturnsError

- **Given** 错题 ID 不存在，Mock 抛出 RpcException(NotFound)
- **When** 调用 GET /api/mistake/{id}
- **Then** 返回 200，包含"错题不存在或无权操作"

### UT-06 DeleteMistake_Unconfirmed_ReturnsSuccess

- **Given** 错题状态为 PendingReview，Mock 删除成功
- **When** 调用 DELETE /api/mistake/{id}
- **Then** 返回 200，包含"删除成功"

### UT-07 DeleteMistake_Confirmed_ReturnsError

- **Given** 错题状态为 Confirmed
- **When** 调用 DELETE /api/mistake/{id}
- **Then** 返回 200，包含"该错题已确认，无法删除"

### UT-08 DeleteMistake_NonExistentId_ReturnsError

- **Given** gRPC 抛出 NotFound
- **When** 调用 DELETE /api/mistake/{id}
- **Then** 返回 200，包含"错题不存在或无权操作"

### UT-09 DeleteMistake_ServiceUnavailable_Returns502

- **Given** gRPC 抛出 Unavailable
- **When** 调用 DELETE /api/mistake/{id}
- **Then** 返回 502

### UT-10 MistakeList_PageSizeOver50_CappedTo50

- **Given** pageSize=100
- **When** 调用 GET /api/mistake/list?studentId=student-1&pageSize=100
- **Then** gRPC 请求中 Size=50（被截断）

## Mock 配置要点

- 所有 gRPC mock Setup 必须使用 `It.IsAny<Metadata>()`, `It.IsAny<DateTime?>()`, `It.IsAny<CancellationToken>()` 作为后三个参数，不可用 `null, null, default`，否则 Moq 无法匹配实际调用
- ReviewStatus 枚举值使用 `ReviewStatus.Confirmed`, `ReviewStatus.PendingReview`（非 `ReviewStatus.ReviewStatusConfirmed`）

## 遗漏的测试场景

- subject/grade 筛选参数
