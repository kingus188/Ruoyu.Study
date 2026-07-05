# 共享库 UT 策略

## 核心原则

**共享逻辑的 UT 在 common/test 下对应 Tests 项目中保留一份，各 Portal 不重复写共享逻辑 UT。**

各 Portal 只为自己特有的本地代码写 UT（如 AuthController、AdminController、AssistantSubjectResolver 等）。

## 共享库 Tests 项目

| Tests 项目 | 路径 | 覆盖范围 |
|-----------|------|---------|
| `Ruoyu.Study.Bff.Shared.TestHost` | `src/services/ruoyu.common/test/Ruoyu.Study.Bff.Shared.TestHost/` | 共享测试宿主：minimal ASP.NET Core 入口 + 测试辅助类（CustomWebApplicationFactory / TestBase / TestAuthHandler / GrpcMockHelper / TestSubjectResolver），被两个 Tests 项目引用 |
| `Ruoyu.Study.MistakeReviewBff.Shared.Tests` | `src/services/ruoyu.common/test/Ruoyu.Study.MistakeReviewBff.Shared.Tests/` | 11 个审核端点（pending-items / pending-reviews / review-detail / review-item / add-item / list / get / reanalyze / reanalyze-jobs / active-jobs / return） |
| `Ruoyu.Study.MistakeUploadBff.Shared.Tests` | `src/services/ruoyu.common/test/Ruoyu.Study.MistakeUploadBff.Shared.Tests/` | 11 个上传端点（upload-part / upload / check-images / pending/list / pending/batch-status / upload-record/list / upload-record/{id} / upload-record/{id}/image/{idx} / upload-record/{id} DELETE / append-images / resubmit） |
| `Ruoyu.Study.Common.Tests` | `src/services/ruoyu.common/test/Ruoyu.Study.Common.Tests/` | 已有：常量、OSS、ThumbnailHelper 等 |
| `Ruoyu.Study.Ai.Shared.Tests` | `src/services/ruoyu.common/test/Ruoyu.Study.Ai.Shared.Tests/` | Ai.Shared 共享库：AiClientOptions / SensitiveDataMasker / OpenAiResponseModels (MessageContentConverter) / OpenAiSseReader (SSE 解析) / OpenAiCompatibleClient (重试/4xx 不重试/CallAsync/CallStreamingAsync) |

合计覆盖 22 个共享端点 + Ai.Shared 共享逻辑。

## TestHost 项目结构

`Ruoyu.Study.Bff.Shared.TestHost` 是一个 `Microsoft.NET.Sdk.Web` 类库，提供共享测试基础设施：

- `Program.cs` — minimal hosting entry，注册 Controllers / MemoryCache / FormOptions，暴露 `public partial class Program` 给 `WebApplicationFactory<Program>` 使用
- `TestInfrastructure/CustomWebApplicationFactory.cs` — mock MistakeGrpcServiceClient + StudentLearningGrpcServiceClient + ISubjectResolver，注册 TestAuthHandler
- `TestInfrastructure/TestBase.cs` — JWT 生成 + 认证 HttpClient 基类
- `TestInfrastructure/TestAuthHandler.cs` — 测试认证 handler（解析 Bearer JWT，构造 ClaimsPrincipal）
- `TestInfrastructure/GrpcMockHelper.cs` — `AsyncUnaryCall<TResponse>` 创建辅助
- `TestInfrastructure/TestSubjectResolver.cs` — 默认返回 `[1, 2, 3]` 的 ISubjectResolver 测试实现

TestHost 引用 `Ruoyu.Study.MistakeReviewBff.Shared` 与 `Ruoyu.Study.MistakeUploadBff.Shared` 两个被测共享库；两个 Tests 项目只引用 TestHost，不直接引用被测库（避免重复编译）。

## UT 测试方式

共享库 UT 使用 `WebApplicationFactory<Program>` 做集成测试：
- mock gRPC Client（MistakeGrpcServiceClient / StudentLearningGrpcServiceClient）
- mock ISubjectResolver（默认返回 `[1, 2, 3]`，覆盖数学/语文/英语科目）
- 真实 HTTP 端到端调用共享 Controller
- 验证响应状态码、响应体、gRPC 调用参数

参考实现：`user_portal/backend/Tests/UploadRecordControllerTests.cs`（已通过 WebApplicationFactory + mock gRPC Client 方式测试共享 UploadRecordController）。

## 各 Portal UT 范围

### teacher_portal
- AuthController UT ✅
- AdminController UT ✅
- StudentController UT ✅
- EnumOptionsController UT ✅
- **不写** MistakeReviewController UT（共享库已覆盖）
- **不写** ImageController UT（若 ImageController 抽到共享库后由共享库覆盖；否则本地覆盖）

### user_portal
- AuthController UT ✅
- UploadRecordController UT → 共享库覆盖
- ImageController UT → 共享库覆盖
- MistakeController UT ✅（学生端 list/get/delete，本地特有）
- StudentController UT ✅
- EnumOptionsController UT ✅

### assistant_portal
- AuthController UT（6 端点，本地特有）
- AdminController UT（13 端点，本地特有）
- AssistantSubjectResolver UT（本地特有）
- AssistantDbService UT（14 方法，本地特有）
- EnumOptionsController UT（本地特有）
- **不写** MistakeReviewController / UploadRecordController UT（共享库已覆盖）

## UT 测试方式

共享库 UT 使用 `WebApplicationFactory<TProgram>` 做集成测试：
- mock gRPC Client（MistakeGrpcServiceClient / StudentLearningGrpcServiceClient）
- mock ISubjectResolver
- 真实 HTTP 端到端调用共享 Controller
- 验证响应状态码、响应体、gRPC 调用参数

参考实现：`user_portal/backend/Tests/UploadRecordControllerTests.cs`（已通过 WebApplicationFactory + mock gRPC Client 方式测试共享 UploadRecordController）。
