# Identity Service 集成

Teacher Portal 使用外部 SignaCore 完成凭据认证与令牌签发，本地只拥有教师业务身份和科目分配。

| 接口 | 方向 | 用途 |
|------|------|------|
| `POST /api/auth/token` | 出 | 密码、短信登录与原 SSO 令牌交换 |
| `POST /api/profile/password` | 出 | Self-service password change using the current Bearer token; [shared contract](../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md#self-service-password-change) |
| `POST /api/auth/callback` | 入 | 返回本地教师身份对应角色 |
| `GET /api/gateway/users/search` | 出 | 管理端搜索 Identity 用户 |
| `POST /api/gateway/users/batch` | 出 | 管理端批量读取 Identity 用户 |

## 认证与令牌

Authority、AppId、AppSecret 沿用 `IdentityService` 配置。共享 `IIdentityTokenExchange` 使用名为 `IdentityService` 的 HttpClient，携带既有 `X-Admin-AppId` 与 `X-Admin-AppSecret`，以 camelCase JSON 调用令牌接口。准确 grant、请求/响应字段和错误处理由 [共享认证能力](../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md) 维护；本地业务行为见 [教师登录](../modules/Auth/Login.md)。

密码使用 `grantType=password` 与 username/password；短信使用 `grantType=sms` 与 phone/code；SSO 保持原 `refresh_token` 交换。两个登录入口仅使用认证返回的 userInfo.userId 查询科目和关联学生，要求本地教师身份与 SignaCore teacher 角色均满足。

登录 HTTP/传输、空响应、非法 JSON、缺必要成功字段返回 502；业务拒绝返回 200 与 success=false，不泄露成功令牌；请求取消传播。学生查询故障由共享 fetcher 降级，细节见教师登录文档。

## 原有角色回调和管理查询

角色回调保持匿名入口和既有 `user_id` 请求、roles/permissions/custom_claims 响应，按教师数据库返回 teacher 角色；不接受密码输入，也不创建账户。

网关搜索接受 keyword/page/pageSize，批量读取接受 userIds；两者携带既有应用头。搜索故障降级为空列表，批量查询故障使用已有信息。管理员的账户搜索与批量读取现由本 Portal 管理端（`/teacher/api/console/*`）经共享 `AdminConsoleIdentityDirectory` 完成，见 [AdminConsole](../modules/AdminConsole.md)；原 `AdminController` 已随 Ruoyu.Admin 停用删除（ADR-0030）。
