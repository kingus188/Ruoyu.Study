# 设置默认学生 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
测试文件：TeacherWebApi.Tests/StudentControllerTests.cs
测试基类：TestBase

## 已有测试场景

### UT-01 SetDefault_WithNoUserId_ShouldReturnUnauthorized
- **Given**：请求中无 NameIdentifier Claim（未登录）
- **When**：调用 SetDefault
- **Then**：返回 401

### UT-02 SetDefault_WithEmptyStudentId_ShouldReturnBadRequest
- **Given**：StudentId 为空
- **When**：调用 SetDefault
- **Then**：返回 400

### UT-03 SetDefault_WithValidRequest_ShouldReturnSuccess
- **Given**：合法 UserId 和 StudentId，gRPC 调用成功
- **When**：调用 SetDefault
- **Then**：返回 200

### UT-04 SetDefault_WithGrpcFailure_ShouldReturn502
- **Given**：gRPC 调用失败（服务不可用）
- **When**：调用 SetDefault
- **Then**：返回 502
