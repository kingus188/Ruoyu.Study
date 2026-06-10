# 设置默认学生 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
现有测试文件：**不存在**（StudentControllerTests.cs 未创建）
测试基类：TestBase

## 当前无测试覆盖

StudentController 目前没有任何单元测试。以下为建议的测试用例。

## 建议的单元测试 — Given-When-Then 格式

### UT-01 SetDefault_WithValidData_ReturnsSuccess

- **Given** 用户已认证，studentId 非空，Mock StudentManagement 返回成功
- **When** 调用 POST /api/student/set-default
- **Then** 返回 200，success=true

### UT-02 SetDefault_WithoutStudentId_ReturnsBadRequest

- **Given** studentId 为空
- **When** 调用 POST /api/student/set-default
- **Then** 返回 400

### UT-03 SetDefault_WithoutAuth_ReturnsUnauthorized

- **Given** 请求未携带 Token
- **When** 调用 POST /api/student/set-default
- **Then** 返回 401

### UT-04 SetDefault_ServiceUnavailable_Returns502

- **Given** StudentManagementGrpcService 抛出 RpcException
- **When** 调用 POST /api/student/set-default
- **Then** 返回 502

## 遗漏的测试场景

- 所有上述场景均未覆盖，需要创建 StudentControllerTests.cs
