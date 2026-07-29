# DocLibrary 移除未使用 QuestionBank 接口设计

## 背景

DocLibrary 当前新增了三条 `/internal/question-bank/*` 只读接口，并使用
`InternalAuth:QuestionBankKey` 作为服务间凭据。仓库中没有实现
QuestionBank → DocLibrary 的 HTTP 调用端，因此这些接口、认证策略和配置目前没有消费方。

同时，DocLibrary `start.sh` 新增了 Identity Authority、可选 AppId/AppSecret、
Cookie Secure 和 QuestionBankKey 等参数。其中 `IdentityService:Authority`、
`IdentityService:Audience`、`IdentityService:RequireHttpsMetadata` 已由
Consul `config/ruoyu/service-endpoints.json` 统一提供。环境变量优先级高于
Consul，重复注入 Authority 会阻止 Consul 配置生效。

## 决策

1. 删除全部 `/internal/question-bank/*` HTTP 接口。
2. 删除 QuestionBank 专用服务认证方案、请求头和 `QuestionBankKey` 配置。
3. 删除只为这些接口存在的 service、domain model、DI 注册和测试。
4. 不恢复导入状态回写接口；`document_parse_imports` 继续作为不自动删除的遗留表。
5. DocLibrary 当前只公开浏览器管理接口，并统一使用 Identity `role=admin`。
6. QuestionBank 真正需要消费 DocLibrary 数据时，必须重新提出包含调用场景、
   数据契约、认证方式和部署配置的独立设计，不预留未使用接口。

## Consul 与本地配置边界

### Consul 共享配置

DocLibrary 继续通过 `AddRuoyuConsulConfiguration` 读取：

- `IdentityService:Authority`
- `IdentityService:Audience`
- `IdentityService:RequireHttpsMetadata`

来源为 `config/ruoyu/service-endpoints.json`。配置优先级保持：

```text
appsettings fallback < Consul KV < environment/command line
```

`start.sh` 不再传入任何 `IdentityService__*` 环境变量，避免覆盖 Consul。

### DocLibrary 本地配置

- `Authentication:CookieSecure` 保留为 DocLibrary Cookie 行为的本地默认值，并
  由 `DOCLIBRARY_COOKIE_SECURE` 覆盖；它属于 DocLibrary 的部署行为，不进入
  Consul 共享配置。
- `IdentityService` 在 `appsettings.json` 中只保留本地开发 fallback：
  `Authority=http://localhost:5002`。
- issuer 使用代码中的稳定默认值 `QuantumZhou.Identity`。
- audience 和 metadata HTTPS 要求使用代码默认值，并可被 Consul 覆盖。

### 删除的配置

- `IDENTITY_AUTHORITY`
- `IDENTITY_APP_ID`
- `IDENTITY_APP_SECRET`
- `DOCLIBRARY_QUESTIONBANK_KEY`
- `IdentityService:AppId`
- `IdentityService:AppSecret`
- `InternalAuth:QuestionBankKey`

Identity bootstrap 管理员在密码登录时直接获得 `role=admin`，不依赖
AppId/AppSecret 或 portal callback，因此删除这些配置不影响 DocLibrary 登录。

## 实现范围

删除：

- `QuestionBankImportEndpoints`
- `QuestionBankImportService`
- `IQuestionBankImportService`
- `QuestionBankReadModels`
- `QuestionBankServiceKeyAuthenticationHandler`
- `InternalAuthOptions`
- `QuestionBankService` 授权策略
- 对应 DI、路由映射和自动化测试

保留：

- `/admin/auth/*` 登录、刷新、登出和 session
- `/admin/*` 管理接口及 `DocLibraryAdmin` 策略
- Identity OIDC/JWKS JWT 校验
- HttpOnly Cookie 会话
- 静态文件、SPA fallback、健康检查和单镜像部署

## 验证

- 所有 `/internal/question-bank/*` 路由均不存在。
- `start.sh` 不包含 Identity 或 QuestionBank 配置映射，只保留
  `DOCLIBRARY_COOKIE_SECURE`。
- DocLibrary 部署时从 Consul 获得 Identity Authority/Audience/metadata 配置。
- Consul 不可用时，本地开发可使用 `appsettings.json` 的 Authority fallback。
- 管理员认证既有测试继续通过。
- DocLibrary 后端构建、测试和前端生产构建通过。
