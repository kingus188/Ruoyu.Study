# 短信登录 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
现有测试文件：test/WebApi.Tests/AuthControllerTests.cs
测试基类：TestBase

> 注：Identity 去 gRPC Phase 1 后，AuthController 的 SmsLogin 改用 HttpClient 调用 `POST /api/auth/token`，测试需将原 `AuthGrpcService.AuthGrpcServiceClient` 的 gRPC Mock 替换为 `HttpMessageHandler` Mock（或 `HttpClient` Mock）。UT-03 / UT-06 描述已同步更新；现有测试代码改造属于测试侧后续工作。

## 单元测试 — Given-When-Then 格式

### UT-01 SendSmsCode_WithValidPhone_ReturnsSuccess

- **Given** Mock Identity HTTP（`POST /api/auth/send-sms-code`）返回 `IdentitySmsCodeResponse { Success = true }`，请求中包含 11 位手机号 "13800138000"
- **When** 调用 POST /api/auth/send-sms-code
- **Then** 返回 200，success=true

### UT-02 SendSmsCode_WithInvalidPhone_ReturnsBadRequest

- **Given** 请求中手机号为 "123"（非 11 位）
- **When** 调用 POST /api/auth/send-sms-code
- **Then** 返回 400

### UT-07 SendSmsCode_IdentityReturnsFailure_ReturnsFailure

- **Given** Mock Identity HTTP（`POST /api/auth/send-sms-code`）返回 `IdentitySmsCodeResponse { Success = false, Message = "rate limited" }`，请求中包含 11 位手机号 "13800138000"
- **When** 调用 POST /api/auth/send-sms-code
- **Then** 返回 200，success=false（AuthController 将 Identity 失败透传为 200 + success=false）

### UT-03 SmsLogin_WithValidCredentials_ReturnsSuccess

- **Given** Mock Identity HTTP（`POST /api/auth/token`）返回成功 Token，Mock StudentLearningGrpc 返回学生列表
- **When** 调用 POST /api/auth/sms-login
- **Then** 返回 200，Success=true，AccessToken 非空，HasStudent=true，Students 有 1 条

### UT-04 Me_WithValidToken_ReturnsUserInfo

- **Given** 请求携带有效 JWT Token，Mock StudentLearningGrpc 返回学生列表
- **When** 调用 GET /api/auth/me
- **Then** 返回 200，UserInfo.UserId="test-user-id"

### UT-05 Me_WithoutToken_ReturnsUnauthorized

- **Given** 请求未携带 Token
- **When** 调用 GET /api/auth/me
- **Then** 返回 401

### UT-06 CheckTeacher_WithValidToken_ReturnsResult

- **Given** 请求携带有效 JWT Token
- **When** 调用 GET /api/auth/check-teacher
- **Then** 返回 200，isTeacher=false（测试环境无 Teacher Portal）

## 遗漏的测试场景

- Identity Service 返回失败（success=false）的 sms-login 场景
- Identity Service 抛出 HttpRequestException 或返回非 2xx 的 sms-login 场景
- Student Service 抛出 RpcException 的降级场景
- 空手机号/空验证码的 sms-login 场景
- /me 接口中 Student Service 降级场景
