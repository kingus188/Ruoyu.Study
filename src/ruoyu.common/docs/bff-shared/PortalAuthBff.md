# PortalAuthBff.Shared — Portal 认证与公共 BFF 共享库

路径：`src/ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared/`

引用方：user_portal / teacher_portal（两端均引用）

职责：抽取两端 Portal 后端中重复的认证、学生、枚举、SSO 等公共逻辑，消除约 1700+ 行重复代码。

## 共享内容清单

### P0 — 高收益、低风险（第一批）

| 共享项 | 路径 | 引用方 | 差异处理 | 消除重复 |
|--------|------|--------|---------|---------|
| `SetDefaultStudentController` | `Controllers/SetDefaultStudentController.cs` | user + teacher | 字节级一致，仅命名空间不同；直接抽取，路由保持 `api/student/set-default` | ~57 行 |
| `EnumOptionsController` | `Controllers/EnumOptionsController.cs` | 两端 | 通过 `EnumOptionsSettings` 配置控制差异：`IncludeClassifications: bool` 控制 user_portal 多返回一组；`UseFullGradeDisplayNames: bool` 控制 user_portal 使用 `FullDisplayNames`（"小学一年级"）而 teacher 使用 `DisplayNames`（"一年级"）；命名风格统一为 camelCase（teacher 现状） | ~125 行 |
| `IStudentInfoFetcher` | `Services/IStudentInfoFetcher.cs` + `Services/StudentInfoFetcher.cs` | 两端 SmsLogin + Me 共 6 处 | 字节级一致子块；通过 `StudentLearningGrpcServiceClient` 注入；返回 `List<StudentInfo>` | ~150 行 |

### P1 — 高收益、需小幅设计（第二批）

| 共享项 | 路径 | 引用方 | 差异处理 | 消除重复 |
|--------|------|--------|---------|---------|
| `PortalSsoControllerBase` | `Controllers/PortalSsoControllerBase.cs` | teacher | 抽象基类，子类提供 `Role`/`RoleFieldName` 两个抽象属性；含 SSO/Callback/CheckXxx 三个端点 | ~240 行 |
| `IRoleStore` | `Services/IRoleStore.cs` | teacher | 接口含 `IsRoleByUserId(userId)` / `IsRoleByPhone(phone)` / `UpdateUserId(phone, userId)`；供 SSO 基类和 `StaffPortalAuthorizationFilter` 使用 | — |
| `StaffPortalAuthorizationFilter` | `Authorization/StaffPortalAuthorizationFilter.cs` + `StaffPortalAuthorizationFilterFactory.cs` + `StaffPortalAuthorizationMvcOptionsExtensions.cs` | teacher | 共享错题控制器的教职身份校验，见下方[教职 Portal 共享控制器授权](#教职-portal-共享控制器授权) | — |
| `IIdentitySmsService` | `Services/IIdentitySmsService.cs` + `Services/IdentitySmsService.cs` | 两端 | 统一采用 `HttpRequestMessage` + 绝对 URL 模式（teacher 现状）；user_portal 需改造；通过 `clientType: "user"/"teacher"` 参数区分 | ~135 行 |
| `IIdentityTokenExchange` | `Services/IIdentityTokenExchange.cs` + `Services/IdentityTokenExchange.cs` | 两端认证 + Sso 共用 | password / sms / refresh_token 令牌交换，接受 `IdentityTokenRequest` 返回 `IdentityTokenResponse` | ~80 行 |

### SignaCore 令牌请求契约

`IIdentityTokenExchange.ExchangeAsync(request, ct)` 使用名为 `IdentitySmsActions` 的 HttpClient，向 `IdentitySmsSettings.Authority` 下的 `POST /api/auth/token` 发送 JSON；每次使用现有 `X-Admin-AppId`、`X-Admin-AppSecret` 请求头。没有新增配置、重试或 `/oauth2/token` 表单协议。

新调用方使用明确的构造方法：

| 构造方法 | 发出的 JSON 字段（camelCase） |
|---|---|
| `IdentityTokenRequest.ForPassword(username, password, clientType)` | `grantType: "password"`、`username`、`password` |
| `IdentityTokenRequest.ForSms(phone, code, clientType)` | `grantType: "sms"`、`phone`、`code` |
| `IdentityTokenRequest.ForRefreshToken(refreshToken, clientType)` | `grantType: "refresh_token"`、`refreshToken` |

`ClientType` 仍是门户标识，不进入令牌请求 JSON。旧四参构造 `(Phone, SmsCode, RefreshToken, ClientType)` 保持短信与 SSO 的源码兼容：短信使用手机号和验证码，SSO 使用空手机号和 refresh token。`Grant` 明确标识唯一请求方式；空白必需字段、未知方式、混入其他方式字段都在发送 HTTP 前抛出 `ArgumentException`。用户名和密码原样发送，不自动裁剪凭据。每次只序列化选中方式所需字段。

成功的 HTTP 响应仍反序列化为原 `IdentityTokenResponse`（`success`、`message`、`accessToken`、`refreshToken`、`expiresIn`、`expiresAt`、`userInfo` 等 camelCase 字段）。下方 disabled-SMS 合同定义新增的可选原因；其他 HTTP 200 业务失败保留 `Success=false`，门户继续按原流程处理。非 2xx、网络异常、空响应或非法 JSON 抛出 `HttpRequestException`；调用方沿用既有 HTTP 错误处理。取消由传入的 CancellationToken 传播为 `OperationCanceledException`。失败日志不记录请求对象、凭据或响应正文；JSON 错误不带可能暴露响应数据的解析异常。请求 record 的 `ToString()` 只显示授权方式，避免输出密码、验证码和 refresh token。

共享回归在 `src/ruoyu.common/test/Ruoyu.Study.PortalAuthBff.Shared.Tests/`：`IdentityTokenExchangeTests` 覆盖三种请求、应用凭据、响应和错误分类、取消与敏感信息；`PortalSsoControllerBaseTests` 覆盖既有 refresh/SSO。验证命令：

```bash
dotnet test src/ruoyu.common/test/Ruoyu.Study.PortalAuthBff.Shared.Tests/Ruoyu.Study.PortalAuthBff.Shared.Tests.csproj --configuration Release
```

此共享层只完成认证交换，权限、学科与关联学生初始化仍由各门户在取得 `userId` 后负责。

### Disabled SMS policy failures

Both anonymous `POST /api/auth/send-sms-code` and `POST /api/auth/sms-login` in every Portal return exactly HTTP403 `{success:false,code:"SMS_LOGIN_DISABLED",message:"短信登录已停用，请使用账号密码登录"}` for the provider's allowlisted disabled-policy result. The action checks the result before membership lookup, phone/userId backfill, subject/student queries or token/user projection. An earlier enabled discovery response is never authorization for an action. The existing11-character send gate and nonblank login input gates run first.

The shared clients read the complete JSON response and inspect actual fields before assigning internal `IdentitySmsFailureReason.Disabled`. Only HTTP200, an object with one exact case-sensitive boolean `success:false`, one string `message` and one exact string `code:"SMS_LOGIN_DISABLED"` proves this reason. Duplicate discriminator fields (including case aliases), absent/null message or success, unknown/missing/null/non-string code, other HTTP statuses and success/code contradictions never prove it. Message content is never matched. Token exchange additionally requires the requested Sms grant; password and refresh never acquire the reason. The internal reason is ignored during JSON serialization and arbitrary upstream codes are not projected.

| Other outcome | Existing behavior |
|---|---|
| Valid success, including contradictory/unknown optional code | Normal successful SMS send or complete token/user validation and authorized login initialization |
| Non-disabled business failure, missing/duplicate discriminator or malformed optional code alone | Legacy decoding/defaults: generic send HTTP200/false/fixed message; login HTTP200/false with its existing message, without token/business initialization |
| Wrong-type required fields, non-object/malformed/empty JSON, non2xx or operational failure | Generic send HTTP200/false/fixed message; sanitized token `HttpRequestException` and Portal502 |
| Other successful2xx | Legacy valid success/business behavior, with no Disabled reason |
| Incoming cancellation before send, during send/read or before result projection, including simultaneous failure | `OperationCanceledException`; no retry or business result |

Each operation owns one10-second deadline covering send and response-content read. Timeout without incoming cancellation uses the ordinary safe failure category above. `AddIdentitySmsActions()` registers a dedicated `IdentitySmsActions` transport in each host; redirects, cookies, decompression, activity-header propagation and default HTTP loggers are disabled. Other uses of the original `IdentityService` client retain their configuration. Requests retain the configured application headers and existing grant/body fields; no caller Bearer, Cookie or selectors are copied and no capability call or retry is added. SMS failure logs contain fixed English categories only, without phone, OTP, credentials, body, tokens or exception objects. Token operational exceptions and logs are similarly sanitized.

Existing successful User student mapping and Teacher membership, role, trusted-phone compatibility/backfill, subjects and students remain unchanged. Authentication cancellation prevents initialization; after successful SMS authentication a later student-query cancellation can follow existing membership work and does not roll it back. SignaCore still owns policy enforcement and its existing failed-auth audit; no BFF database/schema/cache/session policy is added. An uncertain send/timeout/cancellation cannot undo an SMS already accepted by the provider; callers deliberately retry.

Deploy SignaCore containing disabled-reason PR611 (merge `d707ebb471e37bb5226c7c872464bc793b40fd97`) before relying on this403. Older providers omitting the optional code retain generic failure. Rollback removes this mapping and changes no policy, schema or session. Controlled tests use synthetic Identity responses and isolated InMemory membership stores, without real SMS/account/policy/deployment changes.

`IdentitySmsDisabledTests` covers status×grant×success×optional-code and ambiguous-field cases, failures, complete-read deadlines, cancellation priority, no retries and privacy canaries. Each host's `LoginOptionsBoundaryTests` exercises stale enabled discovery followed by exact safe403 and preserved legacy status behavior; `SmsDisabledCancellationTests` proves cancellation propagation and zero membership/subject/student calls before rejection. Existing full auth suites preserve successful SMS/password, roles, backfill, SSO and password-change regressions. Run the shared command above, each Portal's documented Release build/test commands, documentation checker and repository quick check.

### Anonymous login options

Both Portals expose anonymous `GET /api/auth/login-options`. Success is exactly HTTP200 `{ "passwordEnabled": true, "smsLoginEnabled": false }`, with both values taken from SignaCore rather than inferred or defaulted. These booleans describe permitted methods, not account/password existence, admission or SMS delivery. A fresh lookup reads the provider's committed application policy; the BFF has no startup or persistent capability cache.

`AddIdentityLoginOptions()` registers a dedicated `IdentityLoginOptions` client using the host's existing `IdentitySmsSettings` (Authority/AppId/AppSecret). It makes one GET to `{Authority.TrimEnd('/')}/api/gateway/auth-capabilities` with only the configured gateway application headers. Browser query/body/header selectors, Authorization, Cookie and tracing baggage are not forwarded. Its production handler disables redirects, cookies, decompression and activity-header propagation, removes default HTTP loggers, and preserves normal HTTP/HTTPS transport validation. No retry or administrator-app-list read occurs.

The complete send/read operation has one fixed10-second deadline and a4096-byte limit, checked against declared length and actual streamed bytes through EOF. Only HTTP200 with exactly one case-sensitive `passwordEnabled` and `smsLoginEnabled`, each a JSON boolean, is accepted. Missing, duplicate, additional or differently cased fields fail. A valid false is preserved.

| Condition | HTTP and exact body |
|---|---|
| Valid capability response | 200 `{passwordEnabled,smsLoginEnabled}` (booleans only) |
| Missing route, invalid configured credentials, non200 including401/redirect/429, invalid configuration/JSON, oversize, timeout, transport or read failure | 502 `{success:false,code:"LOGIN_OPTIONS_UNAVAILABLE",message:"暂时无法获取登录方式，请使用账号密码登录"}` |
| Incoming cancellation before send, during send/read or before projection | Propagated `OperationCanceledException`; no business response |

`UseLoginOptionsNoStore()` runs after routing and before authentication/authorization in every host. It registers `Cache-Control:no-store` before response start for matched endpoints, including case/trailing-slash variants and early responses. Provider errors never become end-user401 or expose upstream bodies, headers, URIs, credentials or exceptions; logs contain only a fixed English category. Each request owns and disposes its messages, streams and deadline. Concurrent calls remain independent.

This route makes no membership/student calls or state writes and does not gate existing password/SSO/refresh/me/callback flows. Password login remains usable when discovery fails. Displayed options can become stale; direct provider actions remain authoritative and this read does not revoke existing sessions. Operators must deploy a compatible SignaCore version containing capability PR610 (merge `faab5a82ad0accaff539447415d567da98197b65`) before using discovery. No live provider rollout is performed here. Rollback removes the additive route/registrations; it changes no policy or stored state.

`IdentityLoginOptionsClientTests` covers exact JSON, byte4096/4097, dishonest/missing lengths, chunked reads, failures, deterministic deadlines, cancellation priority, fresh independent applications and production-handler redirect/cookie/tracing boundaries on numeric-loopback port0. `LoginOptionsControllerTests` and each host's `LoginOptionsBoundaryTests` cover real DI/routes, three mode fixtures, ignored selectors, safe no-store responses, concurrent freshness and password access during outage. Run the shared test command above plus each Portal's documented Release build/test commands and the repository quick check. These controlled tests require no real SMS/account/deployment.

### Self-service password change

`PasswordChangeController` provides `POST /api/auth/change-password` in both Portals. It uses each host's default validated Bearer principal, with no additional staff-role requirement. Only an exact, ordinal `auth_method=Password` claim can proceed; `Sms`, `RefreshToken` (including SSO), `WeChat`, `LDAP`, missing claims and other case/value variants cannot. An account's historical password credentials do not establish eligibility for its current session.

Input is JSON `{ currentPassword, newPassword }`. Nullable properties let the action reject missing, null or whitespace passwords after checking the claim. Nonblank credentials remain unchanged. Extra fields such as userId, username, authMethod, role and URL never select the identity or upstream. Syntax/type binding errors and unsupported media types use framework 400/415 responses before the action and make no downstream call.

`IIdentityPasswordChangeClient.ChangeAsync` uses the dedicated named `IdentityPasswordChange` client and the existing `IdentitySmsSettings.Authority`: `POST {Authority}/api/profile/password`, camelCase JSON containing only the two passwords, and the same validated access token as Bearer. It attaches no AppId/AppSecret, uses the existing 10-second Identity deadline (including response-content reads), disables redirects and cookies, and has no retry. All two hosts call `AddIdentityPasswordChange()` beside token-exchange registration. Their `UsePasswordChangeNoStore()` middleware runs after routing and before authentication/authorization; it identifies the routed controller, including normal case and trailing-slash matches, and adds `Cache-Control: no-store` even for early 401/403 and model-binding 400/415.

This is the single result model; business envelopes contain exactly camelCase `{ success, code, message }`, with `success=true` only for row 4. Cancellation takes precedence whenever the incoming request token is cancelled.

| # | Condition | HTTP | code | Fixed message | SignaCore call |
|---|---|---|---|---|---|
| 1 | Anonymous or invalid token | 401 | Framework response | Framework response | No |
| 2 | Validated auth_method is not exactly Password | 403 | PASSWORD_CHANGE_NOT_ALLOWED | 仅账号密码登录的用户可以修改密码，请使用账号密码登录后再试 | No |
| 3 | Either password is null or whitespace | 400 | PASSWORD_REQUIRED | 请输入当前密码和新密码 | No |
| 4 | SignaCore 200 with a non-empty valid JSON object and boolean success: true | 200 | PASSWORD_CHANGED | 密码已修改，所有设备都需要重新登录 | Yes |
| 5 | SignaCore 400 with exact message Wrong current password. | 400 | CURRENT_PASSWORD_INCORRECT | 当前密码不正确，多次输错会暂时锁定账号登录 | Yes |
| 6 | SignaCore 400 with a string message starting with Password must (ordinal, case-sensitive) | 400 | NEW_PASSWORD_WEAK | 新密码至少 8 位，且须包含大写字母、小写字母和数字 | Yes |
| 7 | SignaCore 401 | 401 | SESSION_EXPIRED | 登录已失效，请重新登录 | Yes |
| 8 | Other status (including all 3xx), unknown 400 message, invalid/empty JSON, invalid 200 success field, timeout, network or response-read failure | 502 | PASSWORD_CHANGE_UNAVAILABLE | 暂时无法修改密码，请稍后再试 | Yes |
| 9 | Incoming request cancelled before send, during send or during content read | No business response | None | Propagate OperationCanceledException | Possibly |

A 200 body that is null, an array/non-object, or has a missing, false or non-boolean success field is row 8. Only a string 400 message is considered; unknown error text is never returned. A client timeout/OperationCanceledException without incoming cancellation is row 8. No failure is retried. The client redacts request `ToString()`, removes the dedicated HttpClient's default loggers, and emits only fixed English failure messages, with no exception object, credentials, bearer token or downstream body.

Every row writes zero Ruoyu state, files, credentials or cache entries. SignaCore owns credential validation, policy, login-failure counters, transaction ordering and auditing. On success its existing transaction writes the new hash and revokes all identity sessions, refresh-token families and legacy refresh tokens, including the caller's. Already-issued access tokens remain usable until their expiry; this endpoint adds no blacklist or BFF rate limiter. Independent concurrent requests each send once with their own credentials, with no additional BFF ordering guarantee. A 502 or cancellation can happen after SignaCore commits, so the outcome is unknown; a caller can try signing in with the new password. Successful callers must immediately clear their local Portal session. Remote revocation and browser logout are not atomic.

No new configuration, migration, external implementation, login/SSO/JWT change or password-policy duplication is required. Deploy both backend hosts before frontends that use this endpoint. Rollback removes this additive endpoint and its registrations. The separate frontend task owns the drawer/form and successful local logout; deployed SignaCore behavior and real-account acceptance require separate operational verification.

`IdentityPasswordChangeClientTests` and `PasswordChangeControllerTests` cover each result, cancellation/send/read/timeout failures, secrets, one-send behavior, unknown fields and no-store through a shared HTTP test host. Production handler tests use isolated loopback port 0 for 307/308 and cookie replay. Each Portal's `PasswordChangeBoundaryTests` preserves the real default JWT validator with a test signing key/static discovery, covering issuer, signature, expiry, audience (including Admin), claim variants, nullable/binding inputs and DI/controller activation. Teacher use random EF InMemory databases; no real SignaCore, PostgreSQL or account is needed. Run the shared test command above and each Portal's documented backend build/test commands.

### P2 — 工作量大、需 DB 层抽象（暂不推进）

| 共享项 | 当前位置 | 差异处理 | 消除重复 |
|--------|--------|---------|---------|
| `AdminController`（13 端点平行） | teacher | 需先抽 `IRoleAccountStore` 接口；用泛型基类 `RoleAccountController` 处理；各 Portal 实现 Repository | ~800 行 |

## 不抽取清单

| 项 | 理由 |
|------|------|
| `AuthController.SmsLogin` 整方法 | user（学生直接登录）与 teacher（含 DB 角色校验 + JWT 角色判断 + 关联 userId）业务分化大；仅抽内部子块 |
| `user_portal MistakeController` | 与共享 `MistakeReviewController` 权限模型/响应 DTO 完全不同 |
| `user_portal StudentController.GetOpenSubjects` | 仅学生有"开通科目"概念，业务独有 |
| `user_portal AuthController.CheckTeacher` | 学生侧反向查询教师身份，业务独有 |
| `teacher_portal SubjectController` | 已合并入 AdminController（含科目管理） |
| `PortalAdminAuthControllerBase.ValidateAdminRequest` | P0/历史遗留的 `X-Admin-Key` 静态共享密钥认证；admin 端点现统一改用 JWT（`[Authorize(Roles="admin")]`），此基类已移除并删除该共享项 |

## 项目结构

```
src/ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared/
├── Ruoyu.Study.PortalAuthBff.Shared.csproj
├── Authorization/
│   ├── StaffPortalAuthorizationFilter.cs    # 教职 Portal 共享控制器授权（IKMFVO）
│   ├── StaffPortalAuthorizationFilterFactory.cs
│   └── StaffPortalAuthorizationMvcOptionsExtensions.cs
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
- 引用 `Ruoyu.Study.MistakeBff.HttpClients`（StudentLearningGrpcServiceClient）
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

- `IncludeClassifications`：user_portal = true（多返回 Classifications 组），teacher = false
- `UseFullGradeDisplayNames`：user_portal = true（使用 `GradeConstants.FullDisplayNames`，如"小学一年级"），teacher = false（使用 `GradeConstants.DisplayNames`，如"一年级"）。保留各端原有数据，不改业务逻辑
- 两端 `Program.cs` 通过 `services.Configure<EnumOptionsSettings>(opts => { ... })` 注册

### 共享 DTO（`Models/PortalAuthModels.cs`）

- `EnumOption(int Value, string Name, string DisplayName)`：枚举选项 record
- `SetDefaultStudentRequest`：含 `StudentId` 字段
- `StudentInfo`：含 `Id` / `Name` / `Grade` / `GradeName` / `IsDefault` 字段，两端 LoginResponse.Students 统一改用此类型

### IStudentInfoFetcher

- 接口 `IStudentInfoFetcher.FetchAsync(string userId, CancellationToken cancellationToken)` 返回 `List<StudentInfo>`
- 实现内部封装 gRPC 调用 + `GradeConstants.DisplayNames` 映射 + `RpcException` 兜底（日志 + 返回空列表）
- 两端 `Program.cs` 注册 `services.AddSingleton<IStudentInfoFetcher, StudentInfoFetcher>()`
- AuthController 的 SmsLogin / Me 中"学生列表拉取"子块替换为 `await _fetcher.FetchAsync(userId, ct)`，调用方根据 `list.Count > 0` 设置 `HasStudent`

### Admin 认证策略（JWT，已替代 `PortalAdminAuthControllerBase`）

历史上 `PortalAdminAuthControllerBase` 提供 `ValidateAdminRequest()`（读取 `Admin:ApiKey` + 比较 `X-Admin-Key` 请求头），作为 teacher `AdminController` 和 `PortalSsoControllerBase.CheckRoleCore` 的认证方式。

该机制已随 JWT 集成而废弃：
- teacher 的 `/api/admin/*` 管理端点曾改为 `[Authorize(Roles="admin")]`、只供 Ruoyu.Admin 调用；它们已随 Ruoyu.Admin 停用删除（ADR-0030），教师管理改由各 Portal 管理端完成
- `check-teacher` 改为 `[Authorize]`（任意已认证用户），由调用方（user_portal）透传 JWT
- `PortalAdminAuthControllerBase` 已删除；`PortalSsoControllerBase` 不再继承它，直接继承 `ControllerBase`

## 教职 Portal 共享控制器授权

`StaffPortalAuthorizationFilter` 是 `IAsyncAuthorizationFilter`，在模型绑定之前执行。宿主 Portal 在 `AddControllers` 中调用 `options.AddStaffPortalAuthorization(assemblies...)` 传入要保护的共享控制器程序集；过滤器工厂按请求从请求作用域解析 Portal 注册的 `IRoleStore` 和日志器。

- 只处理控制器定义在传入程序集中的 action；标记 `[AllowAnonymous]` 的 action、其他程序集的控制器（包括本库自身的认证、SSO、改密、枚举和默认学生端点）不受影响。
- 账户 ID 取 `ClaimTypes.NameIdentifier`，缺失时取 `sub`；缺失时返回 403 `STAFF_FORBIDDEN`，不查询角色存储。
- `IRoleStore.IsRoleByUserIdAsync` 返回 `false` 时返回 403 `STAFF_FORBIDDEN`；抛出异常（调用方取消除外）时返回 503 `STAFF_CHECK_UNAVAILABLE`，日志只记录异常类型；调用方取消直接透传。

当前 Teacher Portal 为 `Ruoyu.Study.MistakeReviewBff.Shared` 和 `Ruoyu.Study.MistakeUploadBff.Shared` 注册该过滤器；User Portal 不注册。响应体、端点范围和已知边界以 [认证与授权共享组件](../authentication.md#教职-portal-的共享错题端点授权) 为准。单元测试位于 `src/ruoyu.common/test/Ruoyu.Study.PortalAuthBff.Shared.Tests/StaffPortalAuthorizationFilterTests.cs`。

## UT 策略

### 共享库 UT 项目

新建独立测试项目 `src/ruoyu.common/test/Ruoyu.Study.PortalAuthBff.Shared.Tests/`，**不复用** `Bff.Shared.TestHost`（后者面向 gRPC，本共享库面向 HTTP/SSO/Admin 配置，mock 需求差异大）。

项目内自建 TestInfrastructure：
- `CustomWebApplicationFactory<TStartup>`：注册 `MockIdentityHttpHandler`、`MockStudentClient`、`MockRoleStore`、SSO/Admin/EnumOptions 配置
- `TestBase`：提供 `Client`、`Factory`、辅助 mock 方法
- `TestAuthHandler`：认证 mock（参考 user_portal）
- `TestPortalSsoController`：测试用 `PortalSsoControllerBase` 子类，提供 `Role="testrole"` 等抽象属性

### 共享库 UT 覆盖矩阵

| 待测组件 | UT 文件 | 场景数 | 优先级 |
|---------|---------|--------|--------|
| `EnumOptionsController` | `EnumOptionsControllerTests.cs` | 3（user_portal 配置 / teacher 配置 / 匿名访问） | P0 |
| `SetDefaultStudentController` | `SetDefaultStudentControllerTests.cs` | 5（成功 / 缺 studentId 400 / 未登录 401 / gRPC 不可用 502 / Success=false） | P0 |
| `StudentInfoFetcher.FetchAsync` | `StudentInfoFetcherTests.cs` | 3（gRPC 返回列表 / RpcException 返回空 / UserId 为空） | P0 |
| `PortalSsoControllerBase.Sso` | `PortalSsoControllerBaseTests.cs` | 6（Origin Forbid / 缺 token 400 / 角色不符 / Exchange 失败 / Exchange 异常 / 成功 HTML） | P1 |
| `PortalSsoControllerBase.Callback` | `PortalSsoControllerBaseTests.cs` | 3（UserId 空 / 角色匹配 / 角色不匹配） | P1 |
| `PortalSsoControllerBase.CheckRoleCore` | `PortalSsoControllerBaseTests.cs` | 4（userId 命中 / phone 命中 / 都未命中 / RoleFieldName 变化） | P1 |
| `IdentitySmsService.SendAsync` | `IdentitySmsServiceTests.cs` | 4（成功 / Success=false / HttpRequestException / 验证请求路径与体） | P1 |
| `IdentityTokenExchange.ExchangeAsync` | `IdentityTokenExchangeTests.cs` | 三种 grant 的精确请求与响应 / 无效或混用输入 / HTTP 和 JSON 错误 / 取消 / 凭据不进入日志 | P1 |

> Historical refactoring notes for the original three portals.

### 三端重复 UT 清理计划

**A. 立即可删（共享库已有 UT 覆盖）**：
- `src/user_portal/backend/Tests/ImageControllerTests.cs` — `MistakeUploadBff.Shared.Tests/ImageUploadControllerTests.cs` 已覆盖
- `src/user_portal/backend/Tests/UploadRecordControllerTests.cs` — `MistakeUploadBff.Shared.Tests/UploadRecordControllerTests.cs` 已覆盖
  - **删除前比对**：本地含 `ResubmitUploadRecord_*` / `BatchStatus_*` / `AppendImages_*` 等场景，需确认共享库 UT 已覆盖，缺失的先迁移

#### A.1 迁移执行计划（UploadRecordControllerTests）

比对结果：共享库现有 9 个 UT 覆盖 happy path，user_portal 本地 40 个 UT 中 31 个场景缺失，需迁移到 `MistakeUploadBff.Shared.Tests/UploadRecordControllerTests.cs` 后再删除本地文件。

迁移的 31 个场景（按端点分组，已剔除共享库覆盖的 happy path 与 `WithoutStudentId_ReturnsBadRequest` 校验）：

- **PendingList**（2）：`ServiceUnavailable_Returns502` / `WithImages_ReturnsImageUrls`
- **UploadRecordList**（4）：`WithCategoryPending_ReturnsFilteredRecords` / `WithoutStudentId_ReturnsBadRequest` / `ServiceUnavailable_Returns502` / `PageSizeOver50_CappedTo50`
- **GetUploadRecord**（5）：`WithoutStudentId_ReturnsBadRequest` / `ServiceUnavailable_Returns502` / `NonExistentId_ReturnsError` / `WithImages_ReturnsImageUrls` / `WithProcessingStatus_ReturnsNoFailReason`
- **DeleteUploadRecord**（4）：`WithoutStudentId_ReturnsBadRequest` / `ServiceUnavailable_Returns502` / `LockedRecord_ReturnsError` / `NonExistentId_ReturnsError`
- **DeleteImageFromRecord**（3）：`WithoutStudentId_ReturnsBadRequest` / `ServiceUnavailable_Returns502` / `NonExistentRecord_ReturnsError`
- **AppendImages**（5）：`WithoutStudentId_ReturnsBadRequest` / `InvalidPartId_ReturnsBadRequest` / `WithEmptyPartIds_ReturnsBadRequest` / `NonExistentRecord_ReturnsError` / `ServiceUnavailable_Returns502`
- **ResubmitUploadRecord**（7）：`WithoutStudentId_ReturnsBadRequest` / `PendingRecord_ReturnsStatusError` / `ProcessingRecord_ReturnsStatusError` / `NonExistentRecord_ReturnsError` / `GrpcNotFound_ReturnsError` / `GrpcError_Returns502` / `ResetReturnsFalse_ReturnsFailureMessage`
- **BatchStatus**（1）：`WithoutStudentId_ReturnsBadRequest`

迁移后共享库 `UploadRecordControllerTests.cs` 共 40 个 UT（原 9 + 迁移 31），覆盖全部 8 个端点的 happy path + 错误路径 + 校验逻辑。

**B. 待共享库 UT 建立后删除**：
- `src/user_portal/backend/Tests/EnumOptionsControllerTests.cs` — 共享 `EnumOptionsControllerTests` 覆盖
- `src/user_portal/backend/Tests/StudentControllerTests.cs`（5 个用例全测 set-default） — 共享 `SetDefaultStudentControllerTests` 覆盖
- `src/assistant_portal/backend/Tests/EnumOptionsControllerTests.cs` — 共享 `EnumOptionsControllerTests` 覆盖

**C. 部分迁移（teacher/assistant AuthControllerTests）**：
- 删除测共享基类的端点用例：`Sso_*`（teacher 5 + assistant 4）、`Callback_*`（teacher 3 + assistant 3）、`CheckTeacher_*`/`CheckAssistant_*`（teacher 4 + assistant 5）
- 共迁移 24 个用例到共享库 `PortalSsoControllerBaseTests`
- 保留：`SendSmsCode_*` / `SmsLogin_*` / `Me_*`（测本地子类 portal-specific 逻辑）

**D. 保留不动的本地 UT**（Portal 独有业务）：
- user_portal：`AuthControllerTests.cs`、`MistakeControllerTests.cs`
- teacher_portal：`AuthControllerTests.cs`（瘦身后）、`AdminControllerTests.cs`
- assistant_portal：`AuthControllerTests.cs`（瘦身后）、`AdminControllerTests.cs`、`AssistantDbServiceTests.cs`、`AssistantSubjectResolverTests.cs`、`SmokeTests.cs`

### user_portal 失败 UT 修复

**失败测试**：`SendSmsCode_WithValidPhone_ReturnsSuccess`（`src/user_portal/backend/Tests/AuthControllerTests.cs:36-49`）

**根因**：测试未对 Identity HTTP 调用做 mock，导致 `IdentitySmsService` 调用未配置的 `MockIdentityHttpHandler` 返回 null。

**修复方案**（与 assistant_portal 对齐）：
1. 将 `SetupIdentityHttpSuccess` 改为泛型方法 `<T>(T responseObject)`（参考 `assistant_portal/TestBase.cs:114-122`）
2. 在测试方法 Arrange 区添加 `SetupIdentityHttpSuccess(new IdentitySmsCodeResponse { Success = true, Message = "OK" });`
3. 顺手补充 `SendSmsCode_IdentityReturnsFailure_ReturnsFailure` 用例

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
- `AdminController.cs` 直接继承 `ControllerBase`，端点标注 `[Authorize(Roles="admin")]`（JWT 认证，不再使用 `PortalAdminAuthControllerBase`）
- `Program.cs` 注册相关服务 + `IRoleStore` 实现

## 风险点

1. **user_portal HttpClient 模式改造**：原直连 `/api/auth/sms-code`，需改为 `HttpRequestMessage` + 绝对 URL（从 `IdentityService:Authority` 拼接）。需确保 BaseAddress 配置不再依赖。
2. **EnumOptionsController 命名风格变化**：user_portal 原为 PascalCase，统一后变 camelCase。需确认前端兼容（user_portal 前端是否依赖大小写）。
3. **PortalSsoControllerBase 路由**：抽象基类的 `[Route]`/`[ApiController]` 属性继承行为需测试。如不可继承，子类仍需声明路由。
4. **IRoleStore 实现差异**：teacher_portal 用 `TeacherDbService`，assistant_portal 用 `AssistantDbService`，需在各自 `Program.cs` 注册具体实现。
5. **IIdentityTokenExchange 跨场景**：SmsLogin 和 Sso 的 token 交换请求/响应结构略有不同（SmsLogin 含 smsCode，Sso 含 refreshToken）。使用明确 `Grant` 和各方式构造方法，详见上方令牌请求契约。
6. **测试覆盖**：三端后端 UT 现状不均（teacher_portal/assistant_portal 有 AuthControllerTests，user_portal 是否有需确认）。抽取后需确保现有 UT 仍通过。

## 同域连续切换契约

Teacher password login, SMS login, incoming SSO and `GET /teacher/api/auth/me` return the nullable `userInfo.displayName` from the teacher registration alongside the identity login name in `userInfo.username`. The subject list in this response comes from the same teacher record.

Password and SMS login, session restoration and learner business operations read live Teaching Staff membership. Student login and `/me` return `isTeacher` and `studentPortalEnabled`. A teacher without the explicit grant receives an empty learner list and automatically enters `/teacher/`, including from reminders. Existing teachers start with the grant disabled. An administrator can enable it in Teacher Management for a specific linked account. A dual account with confirmed learner mappings may switch either way through its account menu. Checking the default-site option before a successful switch records the destination under the existing browser key `defaultPortal:<accountId>`. A one-time switch preserves the previous preference. Fresh sign-in follows an authorized default, or stays at the entry site if none applies. A student reminder or pending student action keeps a dual account at the student site. Restoring a session preserves the chosen site. With no mapped learner, the student site explains the missing mapping and offers a button to enter the Teacher Portal. An unavailable mapping lookup leaves the student workspace closed until retry.

The [MCP consent page](../../../user_portal/docs/Integration/Mcp.md) keeps teacher-only accounts on `/mcp/authorize`. Its controller checks account links separately from interactive student access. The profile returned by login and session restoration still omits student records for these accounts.

Each switch posts the current bearer and refresh credentials to the destination SSO endpoint. The destination independently checks the same account and its current access. Student admission for teachers requires both the explicit grant and a linked learner. After success the browser replaces the current history entry and clears the source session credentials. A failed exchange preserves them for retry.

The student BFF rejects teacher-only sessions with 403 before authenticated learner operations and inbound student SSO. Membership service failures return 503. Older membership replies without the explicit grant keep teachers restricted. Learner operations continue to enforce their student mappings. The grant permits student-mode actions for all learner profiles linked to this account. Revocation takes effect at the next protected request. Administrator console sessions use their independent policy.

Release the BFFs and matching frontends together. The student-to-teacher handoff requires the existing SignaCore trust between the two portal applications.

## 会话续期契约

决定见 [ADR-0020](../../../../docs/adr/0020-portal-browser-session-renewal.md)。`SessionRefreshController` 在两个 Portal 暴露匿名 `POST /api/auth/refresh`（教职端经代理为 `/teacher/api/auth/refresh`）。

- 请求只读取 JSON `{ refreshToken }`；不读取 Cookie、查询参数、Bearer 或客户端提供的应用标识。经既有 `IIdentityTokenExchange` 以 `IdentityTokenRequest.ForRefreshToken` 和本 Portal 配置的 AppId/AppSecret 调用 SignaCore，同应用轮换由 SignaCore 负责。
- 不做账号、学生、角色或科目投影，不写 Portal 状态；后续业务请求和 `/api/auth/me` 照常判定权限。

| 条件 | HTTP | 响应体 |
|---|---|---|
| SignaCore `success=true` 且 access、refresh token 均非空白 | 200 | `{ success: true, accessToken, refreshToken, expiresIn, expiresAt }` |
| `Sec-Fetch-Site: cross-site` | 403 | `{ success: false, code: "SESSION_REFRESH_FORBIDDEN", message }`，不调用 SignaCore |
| 缺少或空白 `refreshToken` | 400 | `{ success: false, code: "REFRESH_TOKEN_REQUIRED", message }`，不调用 SignaCore |
| SignaCore `success=false`（过期、撤销、已消费、账号停用等） | 401 | `{ success: false, code: "SESSION_EXPIRED", message: "登录已过期，请重新登录" }` |
| 成功结果缺少 access 或 refresh token、HTTP/网络/JSON 失败 | 502 | `{ success: false, code: "SESSION_REFRESH_UNAVAILABLE", message: "暂时无法续期登录，请稍后重试" }` |
| 调用方取消 | — | 传播 `OperationCanceledException` |

成功响应为 `Cache-Control: no-store`；失败响应不包含任何凭据或 SignaCore 原文，日志只记录固定英文类别。续期得到的 access token 的 `auth_method` 为 `RefreshToken`，因此[自助改密](#self-service-password-change)仍要求先用账号密码重新登录。

前端由共享 `utils/sessionRefresh.ts` 调用，时机、并发、轮换竞态和失败处理见 [ADR-0020](../../../../docs/adr/0020-portal-browser-session-renewal.md#决策) 与[前端共享组件](./FrontendShared.md#utils)。

验证：`SessionRefreshControllerTests` 覆盖请求形状、输入与跨站拒绝、拒绝/不完整/HTTP 失败；两个 Portal 的 `LoginOptionsBoundaryTests.SessionRefreshIsAnonymousAndUsesOnlyThisPortalApplicationAsync` 通过真实路由与 DI 验证匿名访问和本 Portal 应用凭据。前端见 `tests/frontend/portal-session-refresh.test.cjs`。

> Historical implementation record from before the Assistant Portal was retired.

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
| `PortalAdminAuthControllerBase` | ✅→已移除 | 原提供 `ValidateAdminRequest()`（`X-Admin-Key` 静态密钥）；随 JWT 集成废弃并删除，admin 端点改用 `[Authorize(Roles="admin")]` |
| `IStudentInfoFetcher` | ✅ | 共享库 `Services/IStudentInfoFetcher.cs` + `Services/StudentInfoFetcher.cs`，使用 `GradeConstants.DisplayNames` 映射 |
| user_portal 改造 | ✅ | 保留 `StudentController.GetOpenSubjects`；删除本地 `EnumOptionsController`；`AuthController` 改用 `IStudentInfoFetcher` |
| teacher_portal 改造 | ✅ | 删除 `StudentController` + `EnumOptionsController`；`AuthController` 改用 `IStudentInfoFetcher`；`AdminController` 直接继承 `ControllerBase` + `[Authorize(Roles="admin")]` |
| assistant_portal 改造 | ✅ | 删除 `EnumOptionsController`；`AuthController` 改用 `IStudentInfoFetcher`；`AdminController` 直接继承 `ControllerBase` + `[Authorize(Roles="admin")]` |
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
| `CallbackRequest` / `CallbackResponse` / `SsoRequest` DTO | ✅ | 共享库 SSO 相关 DTO |
| `IIdentitySmsService` + `IdentitySmsService` | ✅ | 使用 `IHttpClientFactory` + `HttpRequestMessage` + 绝对 URL；普通异常和失败返回 `IdentitySmsResult(false, "验证码发送失败")`；调用方取消传播，明确 Disabled 原因见下方合同 |
| `IIdentityTokenExchange` + `IdentityTokenExchange` | ✅ | 按明确 `Grant` 构造 password / sms / refresh_token 请求体，拒绝空或混用凭据；HTTP/JSON 失败抛 `HttpRequestException`，业务失败 `Success=false` |
| `IRoleStore` | ✅ | 接口含 `IsRoleByUserIdAsync` / `IsRoleByPhoneAsync` / `UpdateUserIdAsync` |
| `PortalSsoControllerBase` | ✅ | 直接继承 `ControllerBase`（不再继承 `PortalAdminAuthControllerBase`），含 SSO/Callback 端点 + protected `CheckRoleCore()`；抽象属性 `Role`/`LocalStoragePrefix`/`DefaultOrigin`/`RoleFieldName`；用 `Dictionary<string, object?>` 构造动态字段名 |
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

## 三端重复 UT 清理完成状态

### 已删除文件

| Portal | 文件 | 删除原因 | 共享库覆盖 |
|--------|------|---------|-----------|
| user_portal | `Tests/ImageControllerTests.cs` | A.2 | `MistakeUploadBff.Shared.Tests/ImageUploadControllerTests.cs`（8 UT） |
| user_portal | `Tests/UploadRecordControllerTests.cs` | A.3 | `MistakeUploadBff.Shared.Tests/UploadRecordControllerTests.cs`（40 UT，含迁移的 31 个场景） |
| user_portal | `Tests/EnumOptionsControllerTests.cs` | B.1 | `PortalAuthBff.Shared.Tests/EnumOptionsControllerTests.cs` |
| user_portal | `Tests/StudentControllerTests.cs` | B.2 | `PortalAuthBff.Shared.Tests/SetDefaultStudentControllerTests.cs` |
| assistant_portal | `Tests/EnumOptionsControllerTests.cs` | B.3 | `PortalAuthBff.Shared.Tests/EnumOptionsControllerTests.cs` |

### 瘦身文件

| Portal | 文件 | 删除方法数 | 保留方法数 | 保留范围 |
|--------|------|----------|----------|---------|
| teacher_portal | `Tests/AuthControllerTests.cs` | 13 | 17 | `SendSmsCode_*`（3）/ `SmsLogin_*`（9）/ `CheckTeacher_*` happy path（1）/ `Me_*`（4） |
| assistant_portal | `Tests/AuthControllerTests.cs` | 13 | 17 | `SendSmsCode_*`（5）/ `SmsLogin_*`（7）/ `Me_*`（5） |

teacher_portal 删除：`Sso_*`（6）/ `Callback_*`（3）/ `CheckTeacher_*`（4）
assistant_portal 删除：`Callback_*`（3）/ `Sso_*`（5）/ `CheckAssistant_*`（5）

### 共享库 UT 迁移

- `MistakeUploadBff.Shared.Tests/UploadRecordControllerTests.cs`：从 9 UT 扩展为 40 UT（迁移 31 个场景，覆盖 8 个端点的 happy path + 错误路径 + 校验逻辑）

### 三端 UT 验证结果

| Portal | UT 结果 |
|--------|--------|
| user_portal | 32 通过 / 0 失败 |
| teacher_portal | 42 通过 / 0 失败 |
| assistant_portal | 94 通过 / 0 失败 |

三端 UT 全部通过，删除/瘦身未引入回归。

### Optional browser single sign-on

For same-origin HTTPS deployments, the BFF negotiates browser session support with the identity provider using the optional X-Browser-Session header on login options. The JSON schema stays unchanged. A Secure HttpOnly host cookie binds the browser to a fresh password or SMS grant. The login action sets a second short-lived HttpOnly cookie only after successful portal checks. Sign-in completes with POST /oauth2/session/bootstrap. Forward this route and its /logout subpath to the issuer, preserving the browser Origin. Restrict proof and ticket cookies to their consumers at the edge. Do not log cookie values.

The portal receives no additional OAuth scopes. Refresh and portal switch operations never issue tickets. A failed handoff leaves the portal usable and requires interactive sign-in at the destination. Explicit logout ends the linked browser session and notifies same-origin tabs. Existing sign-ins must sign in again once. No new portal environment settings are needed.

## Managed renewal contract

With [managed sessions](../../../../docs/adr/0048-managed-portal-sessions.md) enabled, send X-Portal-Session with value managed on same-origin password or SMS login. A successful response sets a Secure HttpOnly host session cookie and returns an opaque handle in this header. Refresh uses POST /api/auth/refresh with the handle, cookie and empty JSON object. A portal switch uses its source bearer, handle and cookie with an empty refreshToken field. Responses carry an access token and a handle. POST /api/auth/session/logout uses the handle and cookie and accepts expired access sessions. No refresh token is returned in managed mode. Missing credentials require sign-in. Retry temporary unavailability later. The issuer decides renewal eligibility on demand. A portal grant can outlive the original login's first refresh token through successful rotations. A denied rotation closes only the affected grant. Portal sign-out still closes both portal grants in that browser.
