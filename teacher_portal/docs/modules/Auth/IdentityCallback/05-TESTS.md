# 身份回调 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
测试文件：TeacherWebApi.Tests/AuthControllerTests.cs
测试基类：TestBase

## 已有测试场景

### UT-01 Callback_WithTeacherUserId_ShouldReturnTeacherRole
- **Given**：userId 在教师表中
- **When**：调用 Callback
- **Then**：返回 roles=["teacher"]

### UT-02 Callback_WithNonTeacherUserId_ShouldReturnEmptyRoles
- **Given**：userId 不在教师表中
- **When**：调用 Callback
- **Then**：返回 roles=[]

### UT-03 Callback_WithEmptyUserId_ShouldReturnEmptyRoles
- **Given**：userId 为空
- **When**：调用 Callback
- **Then**：返回 roles=[]
