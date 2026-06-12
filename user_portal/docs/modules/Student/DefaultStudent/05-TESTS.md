# 设置默认学生 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
测试文件：`test/WebApi.Tests/StudentControllerTests.cs`
测试基类：TestBase

## 已覆盖的单元测试

### UT-01 SetDefault_WithValidData_ReturnsSuccess

- **Given** 用户已认证，studentId 非空，Mock StudentManagement 返回成功
- **When** 调用 POST /api/student/set-default
- **Then** 返回 200，包含"设置成功"

### UT-02 SetDefault_WithoutStudentId_ReturnsBadRequest

- **Given** studentId 为空
- **When** 调用 POST /api/student/set-default
- **Then** 返回 400

### UT-03 SetDefault_WithoutAuth_ReturnsUnauthorized

- **Given** 请求未携带 Token
- **When** 调用 POST /api/student/set-default
- **Then** 返回 401

### UT-04 SetDefault_ServiceUnavailable_Returns502

- **Given** StudentManagementGrpcService 抛出 RpcException(Unavailable)
- **When** 调用 POST /api/student/set-default
- **Then** 返回 502

### UT-05 SetDefault_ServiceReturnsFailure_ReturnsErrorMessage

- **Given** gRPC 返回 Success=false, ErrorMessage="学生不存在"
- **When** 调用 POST /api/student/set-default
- **Then** 返回 200，包含"学生不存在"

## Mock 配置要点

- 所有 gRPC mock Setup 必须使用 `It.IsAny<Metadata>()`, `It.IsAny<DateTime?>()`, `It.IsAny<CancellationToken>()` 作为后三个参数
- SetDefaultStudentRequest 的 proto 类型为 `Ruoyu.Study.Student.Contract.Protos.SetDefaultStudentRequest`，响应为 `BoolResponse`

## 遗漏的测试场景

- userId claim 缺失时的 Unauthorized 路径（当前仅测试无 Token）
