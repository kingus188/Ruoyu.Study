# 教师身份检查 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
测试文件：TeacherWebApi.Tests/AuthControllerTests.cs
测试基类：TestBase

## 已有测试场景

### UT-01 CheckTeacher_WithValidAdminKeyAndTeacherUserId_ShouldReturnTrue
- **Given**：合法 Admin-Key，userId 在教师表中
- **When**：调用 CheckTeacher
- **Then**：返回 { isTeacher: true }

### UT-02 CheckTeacher_WithInvalidAdminKey_ShouldReturn401
- **Given**：无效 Admin-Key
- **When**：调用 CheckTeacher
- **Then**：返回 401
