# 待审核列表 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
现有测试文件：test/TeacherWebApi.Tests/MistakeControllerTests.cs

## 单元测试 — Given-When-Then 格式

### UT-01 PendingItems_WithNoTeacherSubjects_ShouldReturnEmptyList
- **Given**：教师无科目
- **When**：调用 PendingItems
- **Then**：返回空列表

### UT-02 PendingItems_WithSubjectFilterNoPermission_ShouldReturnEmptyList
- **Given**：教师有科目 [1,2]，请求 subjects=99
- **When**：调用 PendingItems
- **Then**：返回 Total=0

### UT-03 PendingItems_WithValidSubjects_ShouldReturnPendingItems
- **Given**：教师有科目 [1]，Mistake 返回待审核条目
- **When**：调用 PendingItems
- **Then**：返回条目列表

### UT-04 PendingItems_ShouldOnlyReturnPendingItems
- **Given**：Mistake 返回 Pending 和 Confirmed 条目
- **When**：调用 PendingItems
- **Then**：仅返回 Pending 状态条目

### UT-05 PendingItems_WithGrpcError_ShouldReturn502
- **Given**：Mistake Service 不可用
- **When**：调用 PendingItems
- **Then**：返回 502

### UT-06 PendingItems_WithPagination_ShouldReturnCorrectPage
- **Given**：2 条待审核，page=2, pageSize=1
- **When**：调用 PendingItems
- **Then**：返回第 2 页 1 条

### UT-07 PendingItems_WithMultiSubjectTeacher_ShouldFilterBySelectedSubjects
- **Given**：教师有科目 [2,3,4]，请求 subjects=2,4
- **When**：调用 PendingItems
- **Then**：仅返回科目 2 和 4 的条目

### UT-08 PendingItems_WithMultiSubjectTeacher_NoFilter_ShouldReturnAllSubjects
- **Given**：教师有科目 [2,3,4]
- **When**：调用 PendingItems（无 subjects 参数）
- **Then**：返回所有科目的条目
