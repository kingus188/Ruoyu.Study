# 助教认证

## 登录接口

两个匿名入口使用同一份 `AssistantLoginResponse`（camelCase），仅认证凭据不同：

| 入口 | JSON 输入 | SignaCore grant |
|---|---|---|
| `POST /api/auth/password-login` | `username`、`password` | `password` |
| `POST /api/auth/sms-login` | `phone`、`code` | `sms` |

账号和密码非空白；密码原样传递，不截断、不去除首尾空格。未知的客户端字段不会用于身份、权限或学生关联。`POST /api/auth/send-sms-code` 沿用现有短信发送契约。

BFF 使用共享 [IdentityTokenExchange](../../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md) 调用 SignaCore `POST /api/auth/token`，继续使用本门户的 Authority、AppId/AppSecret 和回调配置。凭据和令牌不写日志。账户、密码以及教职身份和学生关联的设置由管理员负责，本门户不创建第二套账户。

## 共用身份与业务资料流程

1. 两个入口分别校验输入并构造 grant 请求，进入同一令牌交换及成功结果处理函数。
2. 成功结果必须有 `userInfo`、非空白 `userInfo.userId` 和 `accessToken`。本地身份、科目及关联学生仅以该认证返回的 userId 查询。
3. 优先检查本地助教 userId 身份，同时要求 SignaCore 返回的角色包含 `assistant`（大小写不敏感）。本地身份或角色缺失都拒绝登录。
4. 短信登录可用认证通过的手机号兼容历史 phone 记录；只有本地身份和角色均通过后，才回填手机号/userId。密码登录没有可信手机号，不走手机号匹配或回填，响应手机号取已有 userId 记录，可以为空。
5. 两种登录方式共用本地授权科目及名称映射、共享 `StudentInfoFetcher.FetchAsync(userId)`、`students` 和 `hasStudent` 返回逻辑。学生列表保留默认学生字段；学生服务故障降级为空列表。没有授权科目仍可登录，`GET /api/auth/me` 继续给出尚未分配科目的提示。

成功响应沿用 `success`、`message`、`accessToken`、`refreshToken`、`expiresIn`、`expiresAt`、`isAssistant`、`userInfo`、`students`、`hasStudent`。`userInfo` 含 userId、username、phone、authMethod、roles、subjects、subjectsName、hasSubjects；authMethod 由 SignaCore 返回。

## 错误与取消

- 输入为空或空白：400，不调用认证服务。
- SignaCore 业务失败或本地身份/角色不足：200，`success=false`，无成功令牌、不查询学生；角色不足不回填资料。
- SignaCore HTTP/网络故障、空响应、非法 JSON，或成功结果缺少身份/访问令牌：502，不查询学生。
- 请求取消继续传递至认证服务及学生查询，不重试、不转为成功或学生查询降级。

## 其他认证能力

Identity 回调、check-assistant、`/me` 与共享 SSO 行为继续沿用现有实现；本能力不改变会话存储、刷新、退出、授权模型或数据库结构。教师/助教互斥仍属于现有身份管理流程，登录接口不另发一次远程互斥请求。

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

`backend/Tests/AuthControllerTests.cs` 保留既有短信和 `/me` 回归；`backend/Tests/AuthLoginTests.cs` 覆盖两个匿名入口、grant 请求内容、相同 userId 的业务资料一致性、权限拒绝、历史短信回填、无手机号/科目、学生服务降级、上游异常与取消。

在 `src/assistant_portal/backend/` 运行：

```bash
dotnet build AssistantPortal.sln --configuration Release
dotnet test Tests/AssistantWebApi.Tests.csproj --configuration Release
```

在仓库根目录运行 `python3 tests/documentation/check_docs.py`。本地测试使用模拟 SignaCore/Student 与 EF InMemory，不依赖真实账号或数据库；运行测试不能代替实际部署后的联测。
