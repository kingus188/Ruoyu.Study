# 单点登录 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
现有测试文件：无
测试基类：TestBase

## 当前无测试文件

SSO 功能当前没有单元测试覆盖。

## 建议补充的测试场景

### UT-01 Sso_WithDisallowedOrigin_ShouldReturnForbid
- **Given**：请求 Origin 不在允许源列表中
- **When**：调用 Sso
- **Then**：返回 403

### UT-02 Sso_WithMissingRefreshToken_ShouldReturnBadRequest
- **Given**：表单中没有 refreshToken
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
