# 错题管理 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
现有测试文件：**不存在**（MistakeControllerTests.cs 未创建）
测试基类：TestBase

## 当前无测试覆盖

MistakeController 目前没有任何单元测试。以下为建议的测试用例。

## 建议的单元测试 — Given-When-Then 格式

### UT-01 MistakeList_WithValidStudentId_ReturnsList

- **Given** studentId 非空，Mock MistakeGrpcService 返回分页数据
- **When** 调用 GET /api/mistake/list?studentId=student-1
- **Then** 返回 200，Success=true，Data 非空

### UT-02 MistakeList_WithoutStudentId_ReturnsBadRequest

- **Given** studentId 为空
- **When** 调用 GET /api/mistake/list
- **Then** 返回 400

### UT-03 MistakeList_ServiceUnavailable_Returns502

- **Given** MistakeGrpcService 抛出 RpcException
- **When** 调用 GET /api/mistake/list?studentId=student-1
- **Then** 返回 502

### UT-04 GetMistake_ExistingId_ReturnsDetail

- **Given** 错题 ID 存在，Mock 返回详情
- **When** 调用 GET /api/mistake/{id}
- **Then** 返回 200，Success=true，Data 非空

### UT-05 GetMistake_NonExistentId_ReturnsError

- **Given** 错题 ID 不存在，Mock 抛出 RpcException(NotFound)
- **When** 调用 GET /api/mistake/{id}
- **Then** 返回 200，Success=false

### UT-06 DeleteMistake_Unconfirmed_ReturnsSuccess

- **Given** 错题状态为 PendingReview，Mock 删除成功
- **When** 调用 DELETE /api/mistake/{id}
- **Then** 返回 200，Success=true

### UT-07 DeleteMistake_Confirmed_ReturnsError

- **Given** 错题状态为 Confirmed
- **When** 调用 DELETE /api/mistake/{id}
- **Then** 返回 200，Success=false，"该错题已确认，无法删除"

## 遗漏的测试场景

- 所有上述场景均未覆盖，需要创建 MistakeControllerTests.cs
