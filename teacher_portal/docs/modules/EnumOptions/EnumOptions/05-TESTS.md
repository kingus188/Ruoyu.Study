# 枚举选项 — 测试计划 (TESTS)

测试工具：xUnit + FluentAssertions
现有测试文件：test/TeacherWebApi.Tests/EnumOptionsControllerTests.cs

## 单元测试 — Given-When-Then 格式

### UT-01 GetAll_ShouldReturnAllOptions
- **Given**：无前置条件
- **When**：调用 GetAll
- **Then**：返回 200，value 非空

### UT-02 GetAll_ShouldContainUploadStatuses
- **Given**：无前置条件
- **When**：调用 GetAll
- **Then**：uploadStatuses 列表非空

### UT-03 GetAll_ShouldContainGrades
- **Given**：无前置条件
- **When**：调用 GetAll
- **Then**：grades 列表非空

### UT-04 GetAll_ShouldContainSubjects
- **Given**：无前置条件
- **When**：调用 GetAll
- **Then**：subjects 列表非空

### UT-05 GetAll_ShouldContainReviewStatuses
- **Given**：无前置条件
- **When**：调用 GetAll
- **Then**：reviewStatuses 列表非空

### UT-06 GetAll_ShouldContainErrorTypes
- **Given**：无前置条件
- **When**：调用 GetAll
- **Then**：errorTypes 列表非空
