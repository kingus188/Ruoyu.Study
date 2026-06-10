# 错题列表 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
现有测试文件：test/TeacherWebApi.Tests/MistakeControllerTests.cs

## 单元测试

### UT-01 MistakeList_WithSubjectFilter_ShouldFilterBySelectedSubjects
- **Given**：教师有科目 [2,3,4]，请求 subject=2,4
- **When**：调用 MistakeList
- **Then**：仅返回科目 2 和 4 的错题
