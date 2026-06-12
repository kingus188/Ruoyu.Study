# 单点登录 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
测试文件：TeacherWebApi.Tests/AuthControllerTests.cs
测试基类：TestBase

## 已有测试场景

### UT-01 Sso_WithDisallowedOrigin_ShouldReturnForbid
- **Given**：请求 Origin 不在允许源列表中
- **When**：调用 Sso
- **Then**：返回 Forbid (403)

### UT-02 Sso_WithMissingRefreshToken_ShouldReturnBadRequest
- **Given**：表单中 refreshToken 为空
- **When**：调用 Sso
- **Then**：返回 400

### UT-03 Sso_WithValidTokenAndTeacherRole_ShouldReturnHtml
- **Given**：refreshToken 有效，Identity 返回 teacher 角色
- **When**：调用 Sso
- **Then**：返回 HTML 内容，包含 localStorage.setItem

### UT-04 Sso_WithNonTeacherRole_ShouldReturnHtmlWithNoPermission
- **Given**：refreshToken 有效，但角色不包含 teacher
- **When**：调用 Sso
- **Then**：返回 HTML，跳转到 ?sso=no_permission

### UT-05 Sso_WithIdentityError_ShouldReturnHtmlWithError
- **Given**：Identity 调用抛出异常
- **When**：调用 Sso
- **Then**：返回 HTML，跳转到 ?sso=error
