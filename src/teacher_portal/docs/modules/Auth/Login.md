# 教师登录

教师端提供匿名的 `POST /api/auth/password-login` 与 `POST /api/auth/sms-login`。两种方式只在凭据输入与 SignaCore grant 上不同；认证后的教职身份、角色、科目与学生关联使用同一个 `AuthController.LoginAsync` 流程。

## 输入和响应

| 入口 | JSON 输入 | SignaCore grant |
|------|-----------|----------------|
| `/api/auth/password-login` | `username`、`password` | `password` |
| `/api/auth/sms-login` | `phone`、`code` | `sms` |

空白账号或密码、空白手机号或验证码返回 400，且不调用下游。密码原样传递，不 Trim、不记录、不保存到业务数据库。客户端额外提交的 `userId`、角色或手机号不能给密码登录增加业务身份。

两入口返回现有 `TeacherLoginResponse`，JSON 字段为 camelCase：`success`、`message`、`accessToken`、`refreshToken`、`expiresIn`、`expiresAt`、`isTeacher`、`userInfo`、`students`、`hasStudent`。成功的 `userInfo` 包含认证返回的 `userId`、`username`、`authMethod`、`roles`，以及本地 `phone`、`subjects`、`subjectsName`、`hasSubjects`。学生字段含 `id`、`name`、`grade`、`gradeName`、`isDefault`；无学生返回空列表与 `hasStudent=false`。

发送验证码仍由匿名 `POST /api/auth/send-sms-code` 交给共享 `IIdentitySmsService`，要求 11 位手机号；Disabled 策略的固定403见下方共享合同。

## 共用认证后的处理

1. `IIdentityTokenExchange` 完成对应 grant 交换。SignaCore 业务失败返回 200 与 `success=false`；HTTP/传输、空响应或非法 JSON 返回 502。取消继续传播，不重试为成功。
2. 成功必须带 `userInfo`、非空白 `userInfo.userId`、非空白 `accessToken`，缺任一返回 502，不访问业务数据。
3. 优先用认证返回的 userId 检查 `TeacherDbService.IsTeacherByUserId`。只有成功短信认证的手机号能使用原 `IsTeacherByPhone` 兼容路径。密码账号必须已有 userId 教师记录，用户名不能替代关联键。
4. 本地教师身份与 SignaCore 返回的 `teacher` 角色都必须满足；缺失或空角色列表也拒绝。拒绝返回 200、`success=false`、`isTeacher=false`，不返回令牌、不查学生、不回填资料。
5. 身份与角色均通过后，只有短信入口调用 `UpdateUserId(phone, userId)`，保留按手机号绑定或按 userId 补全已验证手机号的兼容。密码入口不更新手机号、映射、科目；展示手机号取已有 userId 记录，可为空。
6. 通过 `GetSubjectsByUserId(userId)` 获取科目，以共享映射获取名称；通过同一个 `IStudentInfoFetcher.FetchAsync(userId, ct)` 获取关联学生。学生服务故障沿用共享降级为空列表，登录仍成功；请求取消继续传播。

无科目仍允许登录，`GET /api/auth/me` 的现有“尚未分配科目”提示不变。共享 SSO、角色回调、当前用户、退出与 Token 存储/刷新逻辑沿用原契约。账户凭据、教师身份与学生关联配置由管理者在既有系统完成，没有新增账户或关联体系。

相关依赖见 [Identity 集成](../../Integration/IdentityService.md)、[共享认证能力](../../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md)；教师数据仍由 [teacher_accounts](../../database/tables/teacher_accounts.md)、[teacher_subjects](../../database/tables/teacher_subjects.md) 主责。

## Disabled SMS policy

A valid provider disabled-policy failure from either SMS action returns exactly403 `{success:false,code:"SMS_LOGIN_DISABLED",message:"短信登录已停用，请使用账号密码登录"}` before membership/backfill/subject/student work. Legacy failures, password/refresh/SSO and successful initialization keep their existing semantics. Recognition, cancellation/privacy, provider compatibility and unknown-outcome limits are defined in the [shared disabled-SMS contract](../../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md#disabled-sms-policy-failures). `LoginOptionsBoundaryTests` covers stale discovery and direct actions; `SmsDisabledCancellationTests` checks cancellation and zero denied-login business calls. The Release commands below run these controlled tests.

## Login options

Anonymous `GET /api/auth/login-options` reads this Portal's configured SignaCore application on every call. Exact booleans, safe502 failures, no-store headers, cancellation, provider compatibility and display-only limits are defined in the [shared login-options contract](../../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md#anonymous-login-options). Password login remains independent during discovery failure. `backend/Tests/LoginOptionsBoundaryTests.cs` exercises the real route and DI with synthetic provider responses.

## Session renewal

Anonymous `POST /api/auth/refresh` exchanges this Portal's stored refresh token for a new pair through its own SignaCore application, and `useAuth` renews automatically before and after an expired access token ([ADR-0020](../../../../../docs/adr/0020-portal-browser-session-renewal.md)). Results, privacy and no-store behavior are defined in the [shared session-renewal contract](../../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md#会话续期契约). `backend/Tests/LoginOptionsBoundaryTests.cs` exercises the real anonymous route.

## Self-service password change

`POST /api/auth/change-password` accepts `currentPassword` and `newPassword` for an authenticated session whose validated `auth_method` is exactly `Password`. The Portal stores no password; the shared endpoint proxies the change to SignaCore. The result codes, fixed messages, no-store headers, cancellation/unknown-outcome behavior and caller logout responsibility are defined in the [shared password-change contract](../../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md#self-service-password-change).

`backend/Tests/PasswordChangeBoundaryTests.cs` exercises this endpoint through the real default JWT validator, with static test signing keys and a fake outbound client; it does not require a real account or Identity service.

## 验证

测试位于 `backend/Tests/TeacherLoginMethodsTests.cs`、`TeacherLoginWebApplicationFactory.cs` 和现有 `AuthControllerTests.cs`。HTTP 测试使用真实 Portal 路由、JSON 绑定、共享令牌交换与学生获取逻辑，以内存数据库和模拟出站客户端验证两种方式同一身份/科目/学生结果、失败不返令牌不写映射、短信兼容、原样密码、学生降级；直接控制器测试验证取消实参及传播。无需真实账户或 PostgreSQL。

在 `src/teacher_portal/backend/` 执行：

```bash
dotnet build TeacherPortal.sln --configuration Release
dotnet test Tests/TeacherWebApi.Tests.csproj --configuration Release
```

文档修改后在仓库根运行 `python3 tests/documentation/check_docs.py`。真实 SignaCore 账户配置和部署联测属于运维配置，不由本能力测试代办。

## Managed browser sessions

When [managed sessions](../../../../../docs/adr/0048-managed-portal-sessions.md) are enabled a new same-origin browser login stores a portal handle instead of a refresh token. Chat can renew the published grant after the portal tab closes. Explicit portal logout ends the linked browser session for both portals. A rejected refresh ends the affected portal grant. Existing sign-ins retain their previous renewal path.
