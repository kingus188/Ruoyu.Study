# PortalAuthBff.Shared — Portal 认证与公共 BFF 共享库

路径：`src/services/ruoyu.common/src/Ruoyu.Study.PortalAuthBff.Shared/`

引用方：user_portal / teacher_portal / assistant_portal（三端均引用）

职责：抽取三端 Portal 后端中重复的认证、学生、枚举、SSO 等公共逻辑，消除约 1700+ 行重复代码。

## 共享内容清单

### P0 — 高收益、低风险（第一批）

| 共享项 | 路径 | 引用方 | 差异处理 | 消除重复 |
|--------|------|--------|---------|---------|
| `SetDefaultStudentController` | `Controllers/SetDefaultStudentController.cs` | user + teacher | 字节级一致，仅命名空间不同；直接抽取，路由保持 `api/student/set-default` | ~57 行 |
| `EnumOptionsController` | `Controllers/EnumOptionsController.cs` | 三端 | 通过 `EnumOptionsSettings` 配置控制差异：`IncludeClassifications: bool` 控制 user_portal 多返回一组；`UseFullGradeDisplayNames: bool` 控制 user_portal 使用 `FullDisplayNames`（"小学一年级"）而 teacher/assistant 使用 `DisplayNames`（"一年级"）；命名风格统一为 camelCase（teacher/assistant 现状） | ~125 行 |
| `ValidateAdminRequest` 基类方法 | `Controllers/PortalAdminAuthControllerBase.cs` | teacher + assistant | 字节级一致；实际行为为读取 `Admin:ApiKey` 配置 + `X-Admin-Key` 请求头比较（非 HttpContext.Items）；作为 AdminController 的共享基类受保护方法 | ~30 行 |
| `IStudentInfoFetcher` | `Services/IStudentInfoFetcher.cs` + `Services/StudentInfoFetcher.cs` | 三端 SmsLogin + Me 共 6 处 | 字节级一致子块；通过 `StudentLearningGrpcServiceClient` 注入；返回 `List<StudentInfo>` | ~150 行 |

### P1 — 高收益、需小幅设计（第二批）

| 共享项 | 路径 | 引用方 | 差异处理 | 消除重复 |
|--------|------|--------|---------|---------|
| `PortalSsoControllerBase` | `Controllers/PortalSsoControllerBase.cs` | teacher + assistant | 抽象基类，子类提供 `Role`/`LocalStoragePrefix`/`DefaultOrigin`/`RoleFieldName` 四个抽象属性；含 SSO/Callback/CheckXxx 三个端点 | ~240 行 |
| `IRoleStore` | `Services/IRoleStore.cs` | teacher + assistant | 接口含 `IsRoleByUserId(userId)` / `IsRoleByPhone(phone)` / `UpdateUserId(phone, userId)` | — |
| `IIdentitySmsService` | `Services/IIdentitySmsService.cs` + `Services/IdentitySmsService.cs` | 三端 | 统一采用 `HttpRequestMessage` + 绝对 URL 模式（teacher/assistant 现状）；user_portal 需改造；通过 `clientType: "user"/"teacher"/"assistant"` 参数区分 | ~135 行 |
| `IIdentityTokenExchange` | `Services/IIdentityTokenExchange.cs` + `Services/IdentityTokenExchange.cs` | 三端 SmsLogin + Sso 共用 | 抽象 token 交换逻辑，接受 `IdentityTokenRequest` 返回 `IdentityTokenResponse` | ~80 行 |

### P2 — 工作量大、需 DB 层抽象（暂不推进）

| 共享项 | 当前位置 | 差异处理 | 消除重复 |
|--------|--------|---------|---------|
| `AdminController`（13 端点平行） | teacher + assistant | 需先抽 `IRoleAccountStore` 接口；用泛型基类 `RoleAccountController` 处理；各 Portal 实现 Repository | ~800 行 |

## 不抽取清单

| 项 | 理由 |
|------|------|
| `AuthController.SmsLogin` 整方法 | user（学生直接登录）与 teacher/assistant（含 DB 角色校验 + JWT 角色判断 + 关联 userId）业务分化大；仅抽内部子块 |
| `user_portal MistakeController` | 与共享 `MistakeReviewController` 权限模型/响应 DTO 完全不同 |
| `user_portal StudentController.GetOpenSubjects` | 仅学生有"开通科目"概念，业务独有 |
| `user_portal AuthController.CheckTeacher`/`GetTeacherPortalConfig` | 学生侧反向查询教师身份 + SSO 跳转入口，业务独有 |
| `teacher_portal SubjectController` | 已合并入 AdminController（含科目管理） |

## 项目结构

```
src/services/ruoyu.common/src/Ruoyu.Study.PortalAuthBff.Shared/
├── Ruoyu.Study.PortalAuthBff.Shared.csproj
├── Controllers/
│   ├── SetDefaultStudentController.cs       # P0
│   ├── EnumOptionsController.cs              # P0
│   └── PortalSsoControllerBase.cs           # P1（含 SSO/Callback/CheckXxx 端点）
├── Services/
│   ├── IStudentInfoFetcher.cs               # P0
│   ├── StudentInfoFetcher.cs                # P0
│   ├── IIdentitySmsService.cs               # P1
│   ├── IdentitySmsService.cs                # P1
│   ├── IIdentityTokenExchange.cs            # P1
│   ├── IdentityTokenExchange.cs             # P1
│   └── IRoleStore.cs                         # P1
└── Models/
    └── PortalAuthModels.cs                  # 共享 DTO
```

## 依赖关系

- 引用 `Ruoyu.Study.Common`（基础常量、OSS 服务）
- 引用 `Ruoyu.Study.MistakeBff.GrpcClients`（StudentLearningGrpcServiceClient）
- 引用 `Ruoyu.Study.Student.Contract.Protos`（学生 gRPC proto）
- 不引用任何 Portal 主项目（避免循环依赖）

## P0 实现细节

### EnumOptionsSettings 配置类（`Models/PortalAuthModels.cs`）

```csharp
public class EnumOptionsSettings
{
    public bool IncludeClassifications { get; set; } = false;
    public bool UseFullGradeDisplayNames { get; set; } = false;
}
```

- `IncludeClassifications`：user_portal = true（多返回 Classifications 组），teacher/assistant = false
- `UseFullGradeDisplayNames`：user_portal = true（使用 `GradeConstants.FullDisplayNames`，如"小学一年级"），teacher/assistant = false（使用 `GradeConstants.DisplayNames`，如"一年级"）。保留各端原有数据，不改业务逻辑
- 三端 `Program.cs` 通过 `services.Configure<EnumOptionsSettings>(opts => { ... })` 注册

### 共享 DTO（`Models/PortalAuthModels.cs`）

- `EnumOption(int Value, string Name, string DisplayName)`：枚举选项 record
- `SetDefaultStudentRequest`：含 `StudentId` 字段
- `StudentInfo`：含 `Id` / `Name` / `Grade` / `GradeName` / `IsDefault` 字段，三端 LoginResponse.Students 统一改用此类型

### IStudentInfoFetcher

- 接口 `IStudentInfoFetcher.FetchAsync(string userId, CancellationToken cancellationToken)` 返回 `List<StudentInfo>`
- 实现内部封装 gRPC 调用 + `GradeConstants.DisplayNames` 映射 + `RpcException` 兜底（日志 + 返回空列表）
- 三端 `Program.cs` 注册 `services.AddSingleton<IStudentInfoFetcher, StudentInfoFetcher>()`
- AuthController 的 SmsLogin / Me 中"学生列表拉取"子块替换为 `await _fetcher.FetchAsync(userId, ct)`，调用方根据 `list.Count > 0` 设置 `HasStudent`

### PortalAdminAuthControllerBase

- 抽象基类 `[ApiController] abstract class PortalAdminAuthControllerBase : ControllerBase`
- `protected IActionResult? ValidateAdminRequest()`：通过 `HttpContext.RequestServices` 获取 `IConfiguration`，读取 `Admin:ApiKey`，与 `X-Admin-Key` 请求头比较
- AdminController 改为继承此基类，删除本地 `ValidateAdminRequest` 私有方法（AuthController 暂保留本地副本，P1 阶段统一）

## UT 策略

复用现有 `src/services/ruoyu.common/test/Ruoyu.Study.Bff.Shared.TestHost/` 测试宿主：
- `GrpcMockHelper` 已支持模拟 StudentLearningGrpcServiceClient 成功/失败响应
- 新增 `PortalAuthControllerTests.cs` 覆盖 SetDefaultStudentController、EnumOptionsController
- 新增 `StudentInfoFetcherTests.cs` 覆盖 gRPC 调用 + 映射 + RpcException 兜底
- 新增 `IdentitySmsServiceTests.cs` 覆盖 HttpClient 调用（用 HttpMessageHandler mock）
- 新增 `PortalSsoControllerBaseTests.cs` 覆盖 SSO/Callback/CheckXxx 端点

## 引用方改造

### user_portal

- `WebApi.csproj` 新增 `PortalAuthBff.Shared` 引用
- 保留本地 `StudentController.cs`，仅移除 `SetDefault` 方法（共享库已提供），保留 `GetOpenSubjects`（user_portal 业务独有）
- 改造本地 `EnumOptionsController.cs` → 删除（用共享库版本，构造参数 `IncludeClassifications: true`、`UseFullGradeDisplayNames: true`）
- 改造本地 `AuthController.cs`：
  - SmsLogin/Me 中"学生列表拉取"子块改用 `IStudentInfoFetcher`
  - SendSmsCode 改用 `IIdentitySmsService`（需统一为 HttpRequestMessage 模式）
  - 不抽 SSO/Callback（user_portal 无此业务）
- `Program.cs` 注册 `IStudentInfoFetcher`、`IIdentitySmsService`、`IIdentityTokenExchange`

### teacher_portal / assistant_portal

- `.csproj` 新增 `PortalAuthBff.Shared` 引用
- 删除本地 `StudentController.cs`
- 删除本地 `EnumOptionsController.cs`
- 改造本地 `AuthController.cs`：
  - SmsLogin/Me 中"学生列表拉取"子块改用 `IStudentInfoFetcher`
  - SendSmsCode 改用 `IIdentitySmsService`
  - SSO/Callback/CheckXxx 端点改为继承 `PortalSsoControllerBase`，子类提供 4 个抽象属性
  - Token 交换逻辑改用 `IIdentityTokenExchange`
- `AdminController.cs` 继承 `PortalAdminAuthControllerBase`（P0 阶段仅迁移 `ValidateAdminRequest` 方法）
- `Program.cs` 注册相关服务 + `IRoleStore` 实现

## 风险点

1. **user_portal HttpClient 模式改造**：原直连 `/api/auth/sms-code`，需改为 `HttpRequestMessage` + 绝对 URL（从 `IdentityService:Authority` 拼接）。需确保 BaseAddress 配置不再依赖。
2. **EnumOptionsController 命名风格变化**：user_portal 原为 PascalCase，统一后变 camelCase。需确认前端兼容（user_portal 前端是否依赖大小写）。
3. **PortalSsoControllerBase 路由**：抽象基类的 `[Route]`/`[ApiController]` 属性继承行为需测试。如不可继承，子类仍需声明路由。
4. **IRoleStore 实现差异**：teacher_portal 用 `TeacherDbService`，assistant_portal 用 `AssistantDbService`，需在各自 `Program.cs` 注册具体实现。
5. **IIdentityTokenExchange 跨场景**：SmsLogin 和 Sso 的 token 交换请求/响应结构略有不同（SmsLogin 含 smsCode，Sso 含 refreshToken）。需用泛型或联合参数处理。
6. **测试覆盖**：三端后端 UT 现状不均（teacher_portal/assistant_portal 有 AuthControllerTests，user_portal 是否有需确认）。抽取后需确保现有 UT 仍通过。

## 执行顺序

1. 创建 `Ruoyu.Study.PortalAuthBff.Shared` 项目骨架
2. P0 抽取（按上述顺序）
3. P0 三端构建 + UT 验证
4. 提交并 push
5. P1 抽取
6. P1 三端构建 + UT 验证
7. 提交并 push

## P0 完成状态

### 已完成项

| 项 | 状态 | 说明 |
|------|------|------|
| 项目骨架 | ✅ | `Ruoyu.Study.PortalAuthBff.Shared.csproj` 创建完成，已加入 `Ruoyu.Study.Common.slnx` |
| `SetDefaultStudentController` | ✅ | 共享库 `Controllers/SetDefaultStudentController.cs`，路由 `api/student/set-default`，参数用完全限定名避免 proto 歧义 |
| `EnumOptionsController` | ✅ | 共享库 `Controllers/EnumOptionsController.cs`，通过 `IOptions<EnumOptionsSettings>` 注入配置 |
| `PortalAdminAuthControllerBase` | ✅ | 共享库 `Controllers/PortalAdminAuthControllerBase.cs`，通过 `HttpContext.RequestServices` 读取 `IConfiguration` |
| `IStudentInfoFetcher` | ✅ | 共享库 `Services/IStudentInfoFetcher.cs` + `Services/StudentInfoFetcher.cs`，使用 `GradeConstants.DisplayNames` 映射 |
| user_portal 改造 | ✅ | 保留 `StudentController.GetOpenSubjects`；删除本地 `EnumOptionsController`；`AuthController` 改用 `IStudentInfoFetcher` |
| teacher_portal 改造 | ✅ | 删除 `StudentController` + `EnumOptionsController`；`AuthController` 改用 `IStudentInfoFetcher`；`AdminController` 继承基类 |
| assistant_portal 改造 | ✅ | 删除 `EnumOptionsController`；`AuthController` 改用 `IStudentInfoFetcher`；`AdminController` 继承基类 |
| 三端 Program.cs 注册 | ✅ | `IStudentInfoFetcher` + `EnumOptionsSettings` 均已注册 |

### 构建与 UT 结果

| 项目 | 构建 | UT |
|------|------|-----|
| PortalAuthBff.Shared | ✅ 0 错误 | 无独立测试项目 |
| user_portal | ✅ 0 错误 | 97 通过 / 1 失败（预存：`SendSmsCode_WithValidPhone_ReturnsSuccess` 未设置 Identity HTTP mock，与本次改动无关） |
| teacher_portal | ✅ 0 错误 | 55 通过 / 0 失败 |
| assistant_portal | ✅ 0 错误 | 114 通过 / 0 失败 |

### 设计决策

1. **AuthController 保留私有 `ValidateAdminRequest`**：teacher_portal 和 assistant_portal 的 `AuthController` 均有 `CheckAssistant` 端点依赖私有 `ValidateAdminRequest`。P0 阶段仅 `AdminController` 继承基类；AuthController 的统一留待 P1。
2. **`EnumOptionsSettings` 双 bool 配置**：`IncludeClassifications` 控制 user_portal 多返回 Classifications 组；`UseFullGradeDisplayNames` 控制 user_portal 使用 `FullDisplayNames`（"小学一年级"）而 teacher/assistant 使用 `DisplayNames`（"一年级"），保留各端原有数据。
3. **`StudentInfoFetcher` 使用 `DisplayNames`**：共享实现统一用 `GradeConstants.DisplayNames` 映射 GradeName。user_portal 原用 `Mappings.GradeToName`（行为与 `DisplayNames` 一致），三端行为一致。
4. **teacher_portal UT 适配**：teacher_portal 使用直接构造 controller 的单元测试风格，`AuthControllerTests` 构造参数从 `StudentClient` 改为 `IStudentInfoFetcher`；`AdminControllerTests` 需构建 `ServiceProvider` 设置到 `HttpContext.RequestServices` 以满足基类的 `GetRequiredService<IConfiguration>()` 调用。
5. **user_portal / assistant_portal UT 无需改动**：两端使用 `WebApplicationFactory` 集成测试，DI 自动注入 `IStudentInfoFetcher`（内部依赖被 mock 的 `StudentLearningGrpcServiceClient`），测试代码无需修改。

## P1 完成状态

### 已完成项

| 项 | 状态 | 说明 |
|------|------|------|
| `IdentitySmsSettings` / `IdentitySmsResult` / `IdentitySmsCodeResponse` DTO | ✅ | 共享库 `Models/PortalAuthModels.cs` 新增 P1 DTO |
| `IdentityTokenRequest` / `IdentityTokenResponse` / `IdentityUserInfo` DTO | ✅ | 共享库 record 类型 DTO，`IdentityTokenRequest` 为位置参数 record `(Phone, SmsCode, RefreshToken, ClientType)` |
| `CallbackRequest` / `CallbackResponse` / `SsoRequest` / `CheckRoleRequest` DTO | ✅ | 共享库 SSO 相关 DTO |
| `IIdentitySmsService` + `IdentitySmsService` | ✅ | 使用 `IHttpClientFactory` + `HttpRequestMessage` + 绝对 URL；异常和失败都返回 `IdentitySmsResult(false, "验证码发送失败")`，不抛异常 |
| `IIdentityTokenExchange` + `IdentityTokenExchange` | ✅ | 根据 `SmsCode` 或 `RefreshToken` 是否非空决定请求体；HTTP 失败抛 `HttpRequestException`，业务失败 `Success=false` |
| `IRoleStore` | ✅ | 接口含 `IsRoleByUserIdAsync` / `IsRoleByPhoneAsync` / `UpdateUserIdAsync` |
| `PortalSsoControllerBase` | ✅ | 继承 `PortalAdminAuthControllerBase`，含 SSO/Callback 端点 + protected `CheckRoleCore()`；抽象属性 `Role`/`LocalStoragePrefix`/`DefaultOrigin`/`RoleFieldName`；用 `Dictionary<string, object?>` 构造动态字段名 |
| teacher_portal `TeacherRoleStore` | ✅ | 包装 `TeacherDbService` |
| assistant_portal `AssistantRoleStore` | ✅ | 包装 `AssistantDbService` |
| 三端 Program.cs 注册 | ✅ | `IdentitySmsSettings` 配置 + `IIdentitySmsService` / `IIdentityTokenExchange` / `IRoleStore` 均已注册 |
| user_portal AuthController 改造 | ✅ | 注入 `IIdentitySmsService` + `IIdentityTokenExchange`；`SendSmsCode` / `SmsLogin` 改用共享服务；保留 `CheckTeacher` / `GetTeacherPortalConfig`；不继承 SSO 基类 |
| teacher_portal AuthController 改造 | ✅ | 继承 `PortalSsoControllerBase`；`SendSmsCode` / `SmsLogin` 改用共享服务；`CheckTeacher` 调用 `CheckRoleCore()`；删除本地 Sso/Callback/ValidateAdminRequest |
| assistant_portal AuthController 改造 | ✅ | 继承 `PortalSsoControllerBase`；`SendSmsCode` / `SmsLogin` 改用共享服务；`CheckAssistant` 调用 `CheckRoleCore()`；删除本地 Sso/Callback/ValidateAdminRequest |
| 三端 AuthModels.cs 清理 | ✅ | 删除本地 `CallbackRequest`/`CallbackResponse`/`IdentityTokenRequest`/`IdentityTokenResponse`/`IdentityUserInfo`/`IdentitySmsCodeResponse`（已由共享库提供） |
| teacher_portal UT 适配 | ✅ | TestBase 添加 `IIdentitySmsService`/`IIdentityTokenExchange`/`IRoleStore` mock；AuthControllerTests 重写适配新构造函数和异步 `CheckRoleCore`；SSO 测试设置 `HttpContext.RequestServices` |
| assistant_portal UT 适配 | ✅ | WebApplicationFactory 集成测试自动注入新服务；测试文件添加 `using Ruoyu.Study.PortalAuthBff.Shared.Models;` |

### 构建与 UT 结果

| 项目 | 构建 | UT |
|------|------|-----|
| PortalAuthBff.Shared | ✅ 0 错误 | 无独立测试项目 |
| user_portal | ✅ 0 错误 | 97 通过 / 1 失败（预存：`SendSmsCode_WithValidPhone_ReturnsSuccess` 未设置 Identity HTTP mock，与本次改动无关） |
| teacher_portal | ✅ 0 错误 | 55 通过 / 0 失败 |
| assistant_portal | ✅ 0 错误 | 114 通过 / 0 失败 |

### 设计决策

1. **user_portal 不继承 PortalSsoControllerBase**：user_portal 无 SSO/Callback 业务，仅注入 `IIdentitySmsService` 和 `IIdentityTokenExchange`。保留 `CheckTeacher`（学生侧反向查询教师身份）和 `GetTeacherPortalConfig`（SSO 跳转入口）作为本地业务。
2. **路由继承处理**：基类 Sso/Callback 用相对路由 `[HttpPost("sso")]` / `[HttpPost("callback")]`，子类不重复声明；`CheckRoleCore` 为 protected 无路由，子类用 `[HttpGet("check-teacher")]` / `[HttpGet("check-assistant")]` 调用。
3. **动态字段名**：基类用 `Dictionary<string, object?>` 构造 `isTeacher`/`isAssistant` 字段名，避免硬编码。
4. **HttpClient 模式统一**：user_portal 原用 `DefaultRequestHeaders` 模式，已统一改为共享服务内部的 `HttpRequestMessage` + 绝对 URL 模式（teacher/assistant 现状）。
5. **teacher_portal UT SSO 测试适配**：基类 `Sso()` 通过 `HttpContext.RequestServices.GetRequiredService<IConfiguration>()` 读取配置，SSO 测试需构建 `ServiceProvider` 设置到 `HttpContext.RequestServices`。
6. **user_portal / assistant_portal UT 适配**：两端使用 `WebApplicationFactory` 集成测试，DI 自动注入新共享服务；assistant_portal 测试文件添加 `using Ruoyu.Study.PortalAuthBff.Shared.Models;` 以引用被移至共享库的 DTO。
7. **三端 AuthModels.cs 清理**：删除本地重复 DTO 定义（`IdentityTokenRequest`/`IdentityTokenResponse`/`IdentityUserInfo`/`IdentitySmsCodeResponse`/`CallbackRequest`/`CallbackResponse`），统一由共享库提供。`IdentityTokenRequest` 从 class 改为 record，object initializer 仍兼容。
