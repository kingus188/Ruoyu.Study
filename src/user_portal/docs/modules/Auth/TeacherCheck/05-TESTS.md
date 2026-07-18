# 教师身份检查 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
现有测试文件：test/WebApi.Tests/AuthControllerTests.cs（与 SmsLogin 共享）
测试基类：TestBase

## 单元测试 — Given-When-Then 格式

### UT-01 CheckTeacher_WithValidToken_ReturnsResult

- **Given** 请求携带有效 JWT Token
- **When** 调用 GET /api/auth/check-teacher
- **Then** 返回 200，isTeacher=false（测试环境无真实 Teacher Portal）

### UT-02 GetTeacherPortalConfig_ReturnsConfig

- **Given** 任意请求（无需认证），`TeacherPortal:PublicUrl` 配置非空
- **When** 调用 GET /api/auth/teacher-portal-config
- **Then** 返回 200，`url` 字段等于 `TeacherPortal:PublicUrl` 配置值（非空），`ssoPath` 非空

### UT-02a GetTeacherPortalConfig_WithEmptyPublicUrl_ReturnsEmptyUrl

- **Given** 任意请求（无需认证），`TeacherPortal:PublicUrl` 配置为空或未设置
- **When** 调用 GET /api/auth/teacher-portal-config
- **Then** 返回 200，`url` 字段为空字符串（前端将退化为相对路径模式，仅适用于开发环境），`ssoPath` 非空

## 遗漏的测试场景

- Teacher Portal 返回 isTeacher=true 的场景
- Teacher Portal 超时/不可用的降级场景
- AdminApiKey 为空的场景
- userId 为空的场景
