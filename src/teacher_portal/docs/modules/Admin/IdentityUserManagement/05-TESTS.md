# 身份用户管理 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
测试文件：TeacherWebApi.Tests/AdminControllerTests.cs
测试基类：TestBase

## 已有测试场景

### UT-01 SearchIdentityUsers_WithValidAdminKey_ShouldReturnUsers
- **Given**：合法 Admin-Key，Identity 服务已配置且正常返回
- **When**：调用 SearchIdentityUsers
- **Then**：返回 200，success=true

### UT-02 SearchIdentityUsers_WithUnconfiguredIdentity_ShouldReturnEmpty
- **Given**：Identity 服务未配置（Authority/AppId/AppSecret 为空）
- **When**：调用 SearchIdentityUsers
- **Then**：返回 200，success=true（空结果）

### UT-03 GrantTeacherRole_WithValidData_ShouldReturnSuccess
- **Given**：合法 UserId 和科目列表，用户不是教师
- **When**：调用 GrantTeacherRole
- **Then**：返回 200，success=true

### UT-04 GrantTeacherRole_WithEmptySubjects_ShouldReturnBadRequest
- **Given**：科目列表为空
- **When**：调用 GrantTeacherRole
- **Then**：返回 400

### UT-05 GrantTeacherRole_WithAlreadyTeacher_ShouldReturnError
- **Given**：用户已经是教师
- **When**：调用 GrantTeacherRole
- **Then**：返回 200，success=false

### UT-06 RevokeTeacherRole_WithExistingTeacher_ShouldReturnSuccess
- **Given**：UserId 存在于教师表
- **When**：调用 RevokeTeacherRole
- **Then**：返回 200，success=true

### UT-07 RevokeTeacherRole_WithNonTeacher_ShouldReturnError
- **Given**：UserId 不在教师表中
- **When**：调用 RevokeTeacherRole
- **Then**：返回 200，success=false
