# 教师管理 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
测试文件：TeacherWebApi.Tests/AdminControllerTests.cs
测试基类：TestBase

## 已有测试场景

### UT-01 GetTeachers_WithValidAdminJwt_ShouldReturnTeachers
- **Given**：合法 JWT 且具备 `admin` 角色，数据库中有教师记录
- **When**：调用 GetTeachers(keyword, subject, page, pageSize)
- **Then**：返回 200，success=true，并包含 total/page/pageSize

### UT-01b GetTeachers_NormalizesPaginationAndPassesFilters
- **Given**：page 小于 1、pageSize 大于 100，并传入 keyword/subject
- **When**：调用 GetTeachers
- **Then**：数据库服务收到 page=1、pageSize=100 及原始筛选值

### UT-01c GetTeachersPage_FiltersCountsAndPagesInDatabase
- **Given**：数据库存在跨多个学科、用户名和页码的教师记录
- **When**：调用 GetTeachersPage
- **Then**：total 为过滤后总数，items 仅为请求页且顺序稳定

### UT-02 AddTeacher_WithValidData_ShouldReturnSuccess
- **Given**：合法手机号、用户名、科目，手机号不重复
- **When**：调用 AddTeacher
- **Then**：返回 200，success=true

### UT-03 AddTeacher_WithDuplicatePhone_ShouldReturnError
- **Given**：手机号已存在于教师表
- **When**：调用 AddTeacher
- **Then**：返回 200，success=false

### UT-04 AddTeacher_WithInvalidSubject_ShouldReturnBadRequest
- **Given**：科目值无效（如 99）
- **When**：调用 AddTeacher
- **Then**：返回 400

### UT-05 AddTeacher_WithInvalidPhone_ShouldReturnBadRequest
- **Given**：手机号格式不合法（如 "123"）
- **When**：调用 AddTeacher
- **Then**：返回 400

### UT-06 RemoveTeacher_WithExistingPhone_ShouldReturnSuccess
- **Given**：手机号存在于教师表
- **When**：调用 RemoveTeacher
- **Then**：返回 200，success=true

### UT-07 RemoveTeacher_WithNonExistingPhone_ShouldReturnError
- **Given**：手机号不存在于教师表
- **When**：调用 RemoveTeacher
- **Then**：返回 200，success=false

### UT-08 AddTeacherByUserId_WithValidData_ShouldReturnSuccess
- **Given**：合法 UserId、手机号、用户名、科目，UserId 和手机号均不重复，JWT 具备 `admin` 角色
- **When**：调用 AddTeacherByUserId
- **Then**：返回 200，success=true

### UT-09 AddTeacherByUserId_WithDuplicateUserId_ShouldReturnError
- **Given**：UserId 已存在于教师表
- **When**：调用 AddTeacherByUserId
- **Then**：返回 200，success=false

### UT-10 RemoveTeacherByUserId_WithExistingUserId_ShouldReturnSuccess
- **Given**：UserId 存在于教师表
- **When**：调用 RemoveTeacherByUserId
- **Then**：返回 200，success=true
