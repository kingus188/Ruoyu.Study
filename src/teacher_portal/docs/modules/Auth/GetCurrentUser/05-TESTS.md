# 获取当前用户 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
测试文件：TeacherWebApi.Tests/AuthControllerTests.cs
测试基类：TestBase

## 已有测试场景

### UT-01 Me_WithValidToken_ShouldReturnUserInfo
- **Given**：合法 Bearer Token，教师已分配科目，学生服务正常
- **When**：调用 Me
- **Then**：返回完整用户信息（Success=true, IsTeacher=true, 包含 UserInfo、Subjects、Students）

### UT-02 Me_WithNoSubject_ShouldReturnWarningMessage
- **Given**：教师未分配科目
- **When**：调用 Me
- **Then**：Message 包含"尚未分配科目"

### UT-03 Me_WithStudentServiceDown_ShouldDegrade
- **Given**：Student Service 不可用
- **When**：调用 Me
- **Then**：返回用户信息，HasStudent=false
