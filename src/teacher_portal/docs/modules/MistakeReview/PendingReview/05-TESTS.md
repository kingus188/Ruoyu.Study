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

## 多学科筛选查询参数校验 UT

### UT-09 PendingItems_WithInvalidSubjectFormat_ShouldReturnEmptyOrError
- **Given**：请求 subjects 参数包含非数字值（如 "abc"）
- **When**：调用 PendingItems
- **Then**：返回空列表或按可解析部分过滤

### UT-10 PendingItems_WithDuplicateSubjects_ShouldDeduplicate
- **Given**：请求 subjects=1,1,2（包含重复科目）
- **When**：调用 PendingItems
- **Then**：去重后仅按科目 [1,2] 过滤，不重复查询

### UT-11 PendingItems_WithEmptySubjectsParam_ShouldReturnAllTeacherSubjects
- **Given**：请求 subjects 参数为空字符串
- **When**：调用 PendingItems
- **Then**：等同于无 subjects 参数，返回教师所有科目的条目

### UT-12 PendingItems_WithSubjectOutsideTeacherScope_ShouldReturnEmpty
- **Given**：教师有科目 [1,2]，请求 subjects=99（完全不在教师科目范围内）
- **When**：调用 PendingItems
- **Then**：返回 Total=0，Items 为空

### UT-13 PendingItems_WithPartialValidSubjects_ShouldFilterToIntersection
- **Given**：教师有科目 [1,2,3]，请求 subjects=2,99（部分有效部分无效）
- **When**：调用 PendingItems
- **Then**：仅返回科目 2 的条目（取教师科目与请求科目的交集）

### UT-14 PendingReviews_WithSubjectFilter_ShouldFilterBySelectedSubjects
- **Given**：教师有科目 [1,2]，请求 subjects=1
- **When**：调用 PendingReviews（上传记录级别）
- **Then**：仅返回科目 1 的待审核上传记录

### UT-15 PendingReviews_WithPaginationBeyondRange_ShouldReturnEmpty
- **Given**：仅有 2 条待审核记录，请求 page=10, pageSize=10
- **When**：调用 PendingReviews
- **Then**：返回空列表，TotalCount 仍为 2
