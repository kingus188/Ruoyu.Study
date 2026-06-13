# 科目管理 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
测试文件：TeacherWebApi.Tests/AdminControllerTests.cs
测试基类：TestBase

## 已有测试场景

### UT-01 GetTeacherSubjects_WithValidAdminKey_ShouldReturnSubjects
- **Given**：合法 Admin-Key，教师已分配科目
- **When**：调用 GetTeacherSubjects
- **Then**：返回 200，success=true

### UT-02 SetTeacherSubjects_WithValidData_ShouldReturnSuccess
- **Given**：合法 UserId 和科目列表
- **When**：调用 SetTeacherSubjects
- **Then**：返回 200，success=true

### UT-03 SetTeacherSubjects_WithInvalidSubject_ShouldReturnBadRequest
- **Given**：科目值无效（如 99）
- **When**：调用 SetTeacherSubjects
- **Then**：返回 400

### UT-04 SetTeacherSubjects_WithEmptySubjects_ShouldReturnBadRequest
- **Given**：科目列表为空
- **When**：调用 SetTeacherSubjects
- **Then**：返回 400

### UT-05 AddTeacherSubject_WithValidData_ShouldReturnSuccess
- **Given**：合法 UserId 和科目值
- **When**：调用 AddTeacherSubject
- **Then**：返回 200，success=true

### UT-06 AddTeacherSubject_WithInvalidSubject_ShouldReturnBadRequest
- **Given**：科目值无效（如 99）
- **When**：调用 AddTeacherSubject
- **Then**：返回 400

### UT-07 RemoveTeacherSubject_WithValidData_ShouldReturnSuccess
- **Given**：合法 UserId 和科目值
- **When**：调用 RemoveTeacherSubject
- **Then**：返回 200，success=true

### UT-08 GetAvailableSubjects_ShouldReturnAllSubjects
- **Given**：无前置条件
- **When**：调用 GetAvailableSubjects
- **Then**：返回 200，success=true
