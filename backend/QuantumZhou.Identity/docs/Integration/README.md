# 外部系统交互索引

> 本目录承载本服务与外部系统的交互文档。
> 如果交互点同时也是内部功能（如微信登录、回调权限注入），详细设计在 `modules/` 中；
> 本目录侧重于外部系统的接口契约、失败语义和配置要求。

## 交互矩阵

| 外部系统 | 方向 | 接口类型 | 触发场景 | 失败语义 | 详细文档 |
|----------|------|----------|----------|----------|----------|
| WeChat Open Platform | 出 | HTTPS GET | 微信登录 (`grant_type=wechat_code`) | 返回 null，登录失败，无降级 | [GetToken/01-FEATURE.md](../modules/Auth/GetToken/01-FEATURE.md) |
| Business Service Callback | 出 | HTTPS POST | 登录成功且 App 有 CallbackUrl | 返回空 Claims，JWT 仅含基本信息，不阻塞登录 | [RegisterCallback/01-FEATURE.md](../modules/Auth/RegisterCallback/01-FEATURE.md) |
| PostgreSQL | 出 | TCP | 所有数据库操作 | EF Core 重试 3 次（仅 PostgreSQL），失败则请求失败 | [database/README.md](../database/README.md) |

## WeChat Open Platform

- **接口**：`GET /sns/jscode2session?appid={AppId}&secret={AppSecret}&js_code={code}&grant_type=authorization_code`
- **认证**：AppId + AppSecret（配置在 `WeChat:AppId` / `WeChat:AppSecret`）
- **超时**：10 秒（`WechatApiClient` HttpClient Timeout）
- **返回**：`{ openid, session_key, unionid?, errcode?, errmsg? }`
- **失败处理**：`WechatApiClient.CodeToSessionAsync` 捕获所有异常返回 null，SmsValidator 返回 "WeChat authentication failed"
- **代码位置**：`backend/Domain/Services/WeChat/WechatApiClient.cs`

## Business Service Callback

- **接口**：`POST {CallbackUrl}`，请求体 `{ "user_id": "..." }`
- **认证**：无（CallbackUrl 由管理员配置，通过 CallbackUrlValidator 验证合法性）
- **超时**：2 秒（`IdentityConstants.CallbackTimeoutSeconds`）
- **返回**：`{ roles?: string[], permissions?: string[], custom_claims?: Record<string, string> }`
- **URL 验证**：`CallbackUrlValidator` 检查协议（HTTP/HTTPS）、域名白名单、私有 IP 限制
- **失败处理**：`CallbackService.FetchExternalClaimsAsync` 捕获所有异常（含超时），返回空 Claims 列表，登录继续
- **代码位置**：`backend/Domain/CallbackService.cs`、`backend/Domain/Services/CallbackUrlValidator.cs`

## PostgreSQL

- **接口**：TCP（Npgsql）
- **连接字符串**：`ConnectionStrings:PostgreSQL` 配置，密码通过 `DB_PASSWORD` 环境变量注入
- **重试**：`EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: 4s)`
- **代码位置**：`backend/Host/Program.cs`
