# 学生端认证

学生端支持 SignaCore 账号密码和手机号验证码两种认证入口。两种方式仅输入和 grant 不同，均经过 `AuthController.LoginAsync` 的同一令牌交换、成功结果校验和关联学生处理。User Portal 无账户或学生数据主责，不保存密码，改密代理到 SignaCore，也不创建或修改账户与学生的授权关联。

## 接口合同

| 入口 | JSON 输入 | 访问权限 |
|---|---|---|
| `POST /api/auth/password-login` | `username`、`password` | 匿名 |
| `POST /api/auth/sms-login` | `phone`、`code` | 匿名 |
| `POST /api/auth/send-sms-code` | `phone` | 匿名 |
| `GET /api/auth/me` | Bearer Token | 已认证 |

密码入口的账号、密码和短信入口的手机号、验证码必须非空白，否则返回 400 且不调用下游。密码原样传递，不去除空格。请求中的额外 `userId`、`phone`、`role` 等字段不能改变密码认证或学生查询身份。发送验证码保持现有 11 位手机号校验并调用共享短信服务，真实验证码由 SignaCore 管理。

两种登录使用原 `LoginResponse`，JSON 字段保持 camelCase：`success`、`message`、`accessToken`、`refreshToken`、`expiresIn`、`expiresAt`、`userInfo`、`students`、`hasStudent`。`userInfo` 包含 SignaCore 返回的 `userId`、`username`、`authMethod`；认证方式可以不同，不影响业务身份。

## 共用业务流程与错误语义

1. 对应输入构造共享 `IdentityTokenRequest.ForPassword` 或 `ForSms`，ClientType 为 `user`，由同一个 `IIdentityTokenExchange.ExchangeAsync` 调用 SignaCore。
2. SignaCore 业务拒绝时返回 200、`success=false` 和原因，丢弃其可能附带的令牌、用户信息，不查询学生。
3. HTTP、空响应、无效 JSON，或成功结果缺 `userInfo`、非空白 `userId`/`accessToken` 时返回 502，不查询学生、不返回成功令牌。失败日志仅记录固定英文消息，不记录凭据或原始响应。
4. 完整成功后，只以 SignaCore `userInfo.userId` 调用共享 `IStudentInfoFetcher.FetchAsync`。用户名和手机号不是学生关联的查询依据；不额外要求教师角色。
5. 共享查询按现有账户映射返回学生 `id`、`name`、`grade`、`gradeName`、`isDefault`，0/1/多学生均保留顺序和默认学生标记，`hasStudent` 等于列表是否非空。Student 服务异常仍登录成功，返回 `students=[]`、`hasStudent=false`；请求取消向外传播，不降级为成功、不重试认证。

Login and `/me` check teacher membership before resolving student associations. See [Teacher accounts](#teacher-accounts).

共享令牌协议、应用头与配置、学生 HTTP 客户端和降级规则只在[共享认证文档](../../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md)维护。本能力不改变账户配置、持久化、退出、SSO、数据库或部署配置；Token 续期见下方 Session renewal。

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

`backend/Tests/AuthControllerTests.cs` 保留验证码、短信、`/me`、教师检测和 SSO 配置回归；`backend/Tests/LoginMethodsTests.cs` 通过真实匿名 HTTP 路由与共享服务 Mock，验证两个入口的 grant、JSON 输入/输出、相同身份的 0/1/多学生、伪造字段、业务/协议失败、Student 降级，以及认证和学生查询的取消传递。

在 `src/user_portal/backend/` 执行：

```bash
dotnet build UserPortal.sln --configuration Release
dotnet test Tests/WebApi.Tests.csproj --configuration Release
```

仓库根执行 `python3 tests/documentation/check_docs.py`。快速仓库检查跳过本 Portal 的集成分类测试，不能替代以上直接测试。

## Teacher accounts

Password and SMS sign-in, restored sessions, student operation admission, and the teacher handoff follow the [portal access contract](../../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md#同域连续切换契约). Only teachers with an explicit student portal grant and a linked learner can choose either site. The account menu lists the available sites and marks the current one. Selecting the other site opens a confirmation for a one-time switch or a remembered default. The teacher entry in the student profile uses the same confirmation.

## Managed browser sessions

When [managed sessions](../../../../../docs/adr/0048-managed-portal-sessions.md) are enabled a new same-origin browser login stores a portal handle instead of a refresh token. Chat can renew the published grant after the portal tab closes. Explicit portal logout ends the linked browser session for both portals. A rejected refresh ends the affected portal grant. Existing sign-ins retain their previous renewal path.
