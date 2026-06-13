# 枚举选项查询 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
现有测试文件：test/WebApi.Tests/EnumOptionsControllerTests.cs
测试基类：TestBase

## 单元测试 — Given-When-Then 格式

### UT-01 GetAll_ReturnsAllEnumOptions

- **Given** 任意请求
- **When** 调用 GET /api/enum-options
- **Then** 返回 200，UploadStatuses/Grades/Subjects/Classifications/ReviewStatuses/MistakeTypes 均非空

### UT-02 GetAll_ReturnsUploadStatusesWithCorrectStructure

- **Given** 任意请求
- **When** 调用 GET /api/enum-options
- **Then** 返回 200，第一个 UploadStatus 的 Value>0，Name 非空，DisplayName 非空

## 遗漏的测试场景

- 各类枚举的具体值验证（如 Grade 应有 12 项、Subject 应有 9 项）
- Value=0 的 UNSPECIFIED 项是否被排除的验证
