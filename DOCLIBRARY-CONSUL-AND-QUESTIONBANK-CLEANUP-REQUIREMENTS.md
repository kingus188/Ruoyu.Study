# DocLibrary Consul 配置收敛与未使用 QuestionBank 接口移除实施要求

> **给后续实现 Agent：**先完整阅读本文件、仓库根目录 `AGENTS.md`、
> `PROJECT.md`、`.agent/rules/10-docs-routing.md`、`.agent/rules/coding-policy.md`
> 和本文件引用的正式文档。实施时使用 TDD；不得跳过文档、测试和验证步骤。

## 1. 目标

修正 DocLibrary 管理员认证实现中的两个边界问题：

1. DocLibrary 不应在 `start.sh` 中重复注入由 Consul 统一管理的 Identity
   共享配置，避免环境变量覆盖 Consul。
2. 当前仓库没有 QuestionBank → DocLibrary 调用方，因此删除没有消费方的
   `/internal/question-bank/*` 接口、服务认证方案和全部相关配置。

完成后，DocLibrary 只保留以下认证边界：

- 浏览器管理后台使用 QuantumZhou.Identity 默认管理员账户登录。
- 所有真正的 `/admin/*` 管理接口要求有效 Identity JWT 且包含
  `role=admin`。
- Access Token 和 Refresh Token 继续只存于 HttpOnly Cookie。
- SPA、登录入口、静态文件和 `/health` 继续匿名可访问。
- 不再存在 QuestionBank 专用接口、服务密钥或认证策略。

## 2. 已确认的架构事实

### 2.1 Consul 加载机制

DocLibrary 已在
`src/services/ruoyu.doclibrary/src/Host/Program.cs` 中调用：

```csharp
builder.Configuration.AddRuoyuConsulConfiguration(builder.Configuration);
```

共享实现位于：

```text
src/ruoyu.common/backend/Ruoyu.Study.Consul.Shared/
```

配置优先级为：

```text
appsettings fallback < Consul KV < environment variables / command line
```

因此，在 `start.sh` 中传入 `IdentityService__Authority` 会覆盖 Consul，
不是有效的 fallback，而是破坏集中配置。

### 2.2 Identity 共享配置已经存在

Consul 种子文件：

```text
script/env-script/06-consul/config/kv/service-endpoints.json
```

已经包含：

```json
{
  "IdentityService": {
    "Authority": "http://ruoyu-identity:5002",
    "Audience": "QuantumZhou.microservices",
    "RequireHttpsMetadata": false
  }
}
```

本次不得再向该文件增加 DocLibrary 专用配置，也不得在 DocLibrary
`start.sh` 中重复传入以上三个键。

### 2.3 DocLibrary 不需要 Identity AppId/AppSecret

Identity 的 `POST /api/auth/token` 只有在请求携带 AppId 时才执行 gateway
验证。Identity bootstrap 管理员的 `role=admin` 注入独立于 AppId、callback
和 portal 注册。

DocLibrary 的目标是登录 Identity 默认 bootstrap 管理员，不需要注册独立
Identity App。因此必须删除 DocLibrary 的 AppId/AppSecret 配置和请求头逻辑。

### 2.4 QuestionBank 当前没有调用方

仓库中没有实现 QuestionBank → DocLibrary HTTP 客户端。现有
`/internal/question-bank/*` 接口及 `X-DocLibrary-Service-Key` 只有服务端实现，
没有真实消费者。

采用 YAGNI：删除整组接口和凭据。未来出现真实调用需求时，必须重新设计：

- 调用场景；
- 数据契约；
- 服务认证；
- 幂等责任；
- Consul 与部署配置。

不得为了“以后可能使用”保留当前接口。

## 3. 范围与禁止事项

### 3.1 本次范围

- 收敛 DocLibrary `start.sh` 和 `appsettings.json`。
- 删除 Identity AppId/AppSecret 支持。
- 删除全部 QuestionBank internal API 运行时代码。
- 删除 QuestionBank 服务认证策略和密钥配置。
- 删除只服务于上述接口的 domain/service/test 代码。
- 更新相关自动化测试。
- 运行 DocLibrary 后端构建、测试、前端构建和脚本静态验证。

### 3.2 明确禁止

- 不修改 QuantumZhou.Identity 的 `AdminBootstrap` 或角色注入逻辑。
- 不修改 Consul `service-endpoints.json` 中现有 Identity 配置。
- 不把 `QuestionBankKey` 迁移到 Consul；该功能整体删除。
- 不恢复 `/admin/document-parses/importable`。
- 不恢复任何 `import-status` 写回接口。
- 不自动删除数据库中的遗留 `document_parse_imports` 表。
- 不修改现有管理后台 JWT、Cookie、401/403 语义。
- 不引入新 NuGet 或 npm 依赖。
- 不在日志、响应或测试输出中记录密码、Token 或 Cookie。

## 4. 最终配置边界

### 4.1 `start.sh`

文件：

```text
src/services/ruoyu.doclibrary/start.sh
```

删除：

```bash
IDENTITY_AUTHORITY
IDENTITY_APP_ID
IDENTITY_APP_SECRET
DOCLIBRARY_QUESTIONBANK_KEY
```

删除 AppId/AppSecret 成对校验和 QuestionBankKey 必填校验。

从 `docker run` 删除：

```bash
-e IdentityService__Authority=...
-e IdentityService__AppId=...
-e IdentityService__AppSecret=...
-e InternalAuth__QuestionBankKey=...
```

保留 DocLibrary 私有的 Cookie Secure 开关：

```bash
DOCLIBRARY_COOKIE_SECURE="${DOCLIBRARY_COOKIE_SECURE:-false}"
```

以及：

```bash
-e Authentication__CookieSecure="${DOCLIBRARY_COOKIE_SECURE}" \
```

最终 `start.sh` 中不能出现：

```text
IDENTITY_AUTHORITY
IDENTITY_APP_ID
IDENTITY_APP_SECRET
DOCLIBRARY_QUESTIONBANK_KEY
IdentityService__
InternalAuth__
QuestionBankKey
```

### 4.2 `appsettings.json`

文件：

```text
src/services/ruoyu.doclibrary/src/Host/appsettings.json
```

`IdentityService` 只保留本地开发 fallback：

```json
"IdentityService": {
  "Authority": "http://localhost:5002"
}
```

以下值由 `IdentityServiceOptions` 的稳定默认值和 Consul 提供，不在
DocLibrary `appsettings.json` 重复维护：

```text
IdentityService:Issuer
IdentityService:Audience
IdentityService:RequireHttpsMetadata
```

删除：

```json
"AppId": "",
"AppSecret": "",
"InternalAuth": {
  "QuestionBankKey": ""
}
```

保留：

```json
"Authentication": {
  "CookieSecure": false
}
```

解释：

- 本地开发且 Consul 不可用时，Authority fallback 指向 `localhost:5002`。
- Docker/集成部署时，Consul
  `config/ruoyu/service-endpoints.json` 覆盖本地 Authority，并提供 Audience
  和 RequireHttpsMetadata。
- `Issuer` 保持代码默认值 `QuantumZhou.Identity`。

## 5. Identity 客户端修改要求

### 5.1 `IdentityServiceOptions`

修改：

```text
src/services/ruoyu.doclibrary/src/Host/Authentication/IdentityServiceOptions.cs
```

目标结构：

```csharp
public sealed class IdentityServiceOptions
{
    public const string SectionName = "IdentityService";

    public string Authority { get; set; } = string.Empty;
    public string Issuer { get; set; } = "QuantumZhou.Identity";
    public string Audience { get; set; } = "QuantumZhou.microservices";
    public bool RequireHttpsMetadata { get; set; }
}
```

必须删除：

```csharp
AppId
AppSecret
```

### 5.2 `IdentityAuthenticationService`

修改：

```text
src/services/ruoyu.doclibrary/src/Host/Authentication/IdentityAuthenticationService.cs
```

要求：

- 构造函数不再接收 `IOptions<IdentityServiceOptions>`。
- 删除 `_options` 字段。
- 删除 AppId/AppSecret 成对校验。
- 所有 token、refresh、revoke 请求都不发送：

```http
X-Admin-AppId
X-Admin-AppSecret
```

- 保留现有正确 camelCase 请求字段：

```json
{
  "grantType": "password",
  "username": "...",
  "password": "..."
}
```

和：

```json
{
  "grantType": "refresh_token",
  "refreshToken": "..."
}
```

- 保留现有错误映射、超时处理和敏感信息日志约束。
- `HttpClient.BaseAddress` 仍由 `Program.cs` 使用 Consul 合并后的
  `IdentityServiceOptions.Authority` 配置。

## 6. 删除 QuestionBank 运行时代码

完整删除以下文件：

```text
src/services/ruoyu.doclibrary/src/Host/Authentication/InternalAuthOptions.cs
src/services/ruoyu.doclibrary/src/Host/Authentication/QuestionBankServiceKeyAuthenticationHandler.cs
src/services/ruoyu.doclibrary/src/Service/Endpoints/QuestionBankImportEndpoints.cs
src/services/ruoyu.doclibrary/src/Service/QuestionBankImportService.cs
src/services/ruoyu.doclibrary/src/Domain/Services/IQuestionBankImportService.cs
src/services/ruoyu.doclibrary/src/Domain/Models/QuestionBankReadModels.cs
src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/QuestionBankImportServiceTests.cs
src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/TestHelpers/QuestionBankTestData.cs
```

确认删除前先使用 `rg` 验证这些类型没有其他消费者。当前已知
`QuestionBankTestData` 仅由 `QuestionBankImportServiceTests` 使用。

## 7. 清理注册、策略和常量

### 7.1 `Program.cs`

修改：

```text
src/services/ruoyu.doclibrary/src/Host/Program.cs
```

删除：

- `InternalAuthOptions` 配置绑定。
- `QuestionBankServiceKeyAuthenticationHandler` authentication scheme。
- `QuestionBankService` authorization policy。
- `IQuestionBankImportService` / `QuestionBankImportService` DI 注册。
- `app.MapQuestionBankImportEndpoints()`。

必须保留：

- JWT Bearer authentication。
- `DocLibraryAdmin` policy。
- `/admin/auth/*`。
- 全部现有管理 route group。
- `/health`、静态文件和 SPA fallback。

### 7.2 `DocLibraryAuthenticationConstants`

修改：

```text
src/services/ruoyu.doclibrary/src/Host/Authentication/DocLibraryAuthenticationConstants.cs
```

最终只保留：

```csharp
public const string AccessCookieName = "doclibraryAccessToken";
public const string RefreshCookieName = "doclibraryRefreshToken";
```

删除：

```csharp
QuestionBankScheme
QuestionBankHeaderName
```

### 7.3 `DocLibraryAuthorizationPolicies`

修改：

```text
src/services/ruoyu.doclibrary/src/Service/Endpoints/DocLibraryAuthorizationPolicies.cs
```

最终只保留：

```csharp
public const string Admin = "DocLibraryAdmin";
```

删除：

```csharp
QuestionBank
```

## 8. 测试修改要求

实施必须遵守 TDD：先修改测试形成失败证据，再删除实现并恢复通过。

### 8.1 Identity HTTP 契约测试

修改：

```text
src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Authentication/IdentityAuthenticationServiceTests.cs
```

将：

```csharp
PasswordGrantAsync_UsesCamelCaseContractAndConfiguredAppHeaders
```

改为表达新行为的测试，例如：

```csharp
PasswordGrantAsync_UsesCamelCaseContractWithoutAppHeaders
```

断言：

```csharp
captured.Headers.Contains("X-Admin-AppId").Should().BeFalse();
captured.Headers.Contains("X-Admin-AppSecret").Should().BeFalse();
```

继续断言：

```csharp
json.RootElement.GetProperty("grantType").GetString().Should().Be("password");
json.RootElement.GetProperty("username").GetString().Should().Be("admin");
json.RootElement.GetProperty("password").GetString().Should().Be("password-value");
json.RootElement.TryGetProperty("grant_type", out _).Should().BeFalse();
```

删除：

```csharp
Constructor_UnpairedAppCredentials_Throws
```

测试 helper `CreateService` 不再创建 `IdentityServiceOptions`，目标调用：

```csharp
return new IdentityAuthenticationService(
    client,
    NullLogger<IdentityAuthenticationService>.Instance);
```

删除不再使用的：

```csharp
using Microsoft.Extensions.Options;
```

### 8.2 路由边界测试

修改：

```text
src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Authentication/AuthorizationBoundaryTests.cs
```

删除以下测试：

```text
InternalPolicy_MissingOrWrongServiceKey_Returns401
InternalPolicy_CorrectServiceKey_ReachesEndpoint
QuestionBankReadApi_CorrectServiceKey_ReachesRealEndpoint
QuestionBankReadApi_InvalidPagination_IsNormalized
InternalPolicy_AdminCookieOnly_Returns401
```

删除 test host 中：

- `InternalAuth:QuestionBankKey` 测试配置。
- `IQuestionBankImportService` mock。
- `InternalAuthOptions` 配置绑定。
- QuestionBank authentication scheme。
- QuestionBank authorization policy。
- `app.MapQuestionBankImportEndpoints()`。
- `/internal/question-bank/test` 测试端点。

保留并扩展“不映射”测试。至少验证以下 route pattern 不存在：

```text
/internal/question-bank/document-parses
/internal/question-bank/document-parses/{parseId:guid}/blocks
/internal/question-bank/images/{imageId:guid}
/admin/document-parses/importable
/admin/document-parses/{parseId:guid}/import-status
```

不要通过请求这些路径并断言 SPA fallback 的 200 来判断接口不存在；应继续读取
`EndpointDataSource` 并断言 route pattern 未注册，避免 SPA fallback 造成假阳性。

删除不再使用的：

```csharp
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
```

仅在编译器确认无其他用途后删除 using。

### 8.3 删除 QuestionBank service 测试

删除：

```text
QuestionBankImportServiceTests.cs
TestHelpers/QuestionBankTestData.cs
```

原因是对应产品能力整体删除，不保留针对不存在 service 的单元测试。

### 8.4 必须保留的认证回归

以下测试不得删除或放宽：

- 未登录管理 API 返回 401。
- 普通用户 JWT 返回 403。
- 管理员 Bearer JWT 可以进入真实管理端点。
- 管理员 Access Cookie 可以进入真实管理端点。
- 正确管理员登录建立 HttpOnly Cookie。
- 错误密码不能登录。
- 普通用户不能建立管理员会话。
- issuer、audience、签名、有效期和 `role=admin` 校验。
- refresh 轮换与失败清 Cookie。
- logout 撤销与无条件清 Cookie。
- `/health`、SPA 和静态入口匿名。
- 上传操作使用 JWT `sub` 作为 `CreatedBy`。

## 9. 正式文档状态

文档先行工作已经在提交 `6806367b` 完成。实现 Agent 应先复核，不得回退：

```text
docs/superpowers/specs/2026-07-29-doclibrary-remove-unused-questionbank-interface-design.md
src/services/ruoyu.doclibrary/docs/modules/AdminAuthentication/
src/services/ruoyu.doclibrary/docs/overview/
src/services/ruoyu.doclibrary/docs/development/
src/services/ruoyu.doclibrary/docs/database/tables/document_parse_imports.md
src/ruoyu.common/docs/consul-shared.md
PROJECT.md
```

`src/services/ruoyu.doclibrary/docs/modules/QuestionBankImport/` 已从正式文档中删除。

如果实现发现规格与真实代码冲突，必须先修正文档，再继续改实现。

## 10. 推荐实施顺序

### Task 1：先修改测试

- 修改 Identity 请求契约测试，要求不发送 AppId/AppSecret。
- 修改路由边界测试，要求所有 QuestionBank route pattern 不存在。
- 运行聚焦测试并记录预期失败。

命令：

```bash
dotnet test src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Ruoyu.Study.DocLibrary.Tests.csproj \
  --configuration Release \
  --filter "FullyQualifiedName~IdentityAuthenticationServiceTests|FullyQualifiedName~AuthorizationBoundaryTests"
```

预期：修改测试后、实现修改前至少存在与 App headers 或 internal route
仍然存在相关的失败。

### Task 2：删除 QuestionBank 能力

- 删除第 6 节列出的文件。
- 清理第 7 节列出的 DI、scheme、policy、constant 和 route mapping。
- 运行聚焦测试直到通过。

### Task 3：收敛 Identity 客户端

- 删除 AppId/AppSecret options 和请求头逻辑。
- 保持 camelCase token/refresh/revoke 契约。
- 运行 `IdentityAuthenticationServiceTests`。

### Task 4：收敛配置

- 按第 4 节修改 `start.sh` 和 `appsettings.json`。
- 不改 Consul `service-endpoints.json`。
- 执行脚本语法和静态扫描。

### Task 5：完整验证

- 后端 build。
- 后端全量测试。
- 前端生产 build。
- 路由、配置、敏感字段扫描。
- `git diff --check`。

每个 Task 独立提交，提交信息建议：

```text
test(doclibrary): specify removed QuestionBank boundary
refactor(doclibrary): remove unused QuestionBank integration
refactor(doclibrary): rely on Consul Identity configuration
```

## 11. 验证命令与预期

### 11.1 后端构建

```bash
cd src/services/ruoyu.doclibrary/src
dotnet build Ruoyu.Study.DocLibrary.sln --configuration Release
```

预期：

- exit code 0；
- 0 个编译错误；
- 不新增 warning。

### 11.2 后端测试

```bash
cd src/services/ruoyu.doclibrary/src
dotnet test Tests/Ruoyu.Study.DocLibrary.Tests/Ruoyu.Study.DocLibrary.Tests.csproj \
  --configuration Release \
  --no-build
```

预期：

- 0 failed；
- 测试总数会因删除 QuestionBank 能力而低于当前 209，这是预期；
- 所有管理员认证测试继续通过。

### 11.3 前端构建

```bash
cd src/services/ruoyu.doclibrary/frontend
npm run build
```

预期：exit code 0。不得修改前端认证行为。

### 11.4 启动脚本语法

Windows Git Bash：

```powershell
& 'C:\Program Files\Git\bin\bash.exe' -n `
  'src/services/ruoyu.doclibrary/start.sh'
```

Linux/macOS：

```bash
bash -n src/services/ruoyu.doclibrary/start.sh
```

预期：exit code 0。

### 11.5 配置和遗留符号扫描

```bash
rg -n \
  "QuestionBankImport|QuestionBankService|QuestionBankKey|X-DocLibrary-Service-Key|InternalAuth|IDENTITY_AUTHORITY|IDENTITY_APP_ID|IDENTITY_APP_SECRET|DOCLIBRARY_QUESTIONBANK_KEY|IdentityService__" \
  src/services/ruoyu.doclibrary \
  -g "*.cs" -g "*.json" -g "*.sh" -g "!bin" -g "!obj"
```

预期：无输出。

以下扫描必须只命中 `DOCLIBRARY_COOKIE_SECURE` 和
`Authentication__CookieSecure`：

```bash
rg -n "DOCLIBRARY_COOKIE_SECURE|Authentication__CookieSecure" \
  src/services/ruoyu.doclibrary/start.sh
```

确认 Consul 仍包含共享 Identity 配置：

```bash
rg -n "IdentityService|Authority|Audience|RequireHttpsMetadata" \
  script/env-script/06-consul/config/kv/service-endpoints.json
```

### 11.6 路由和权限扫描

```bash
rg -n "MapGroup|RequireAuthorization|AllowAnonymous" \
  src/services/ruoyu.doclibrary/src \
  -g "*.cs" -g "!bin" -g "!obj"
```

人工核对：

- 管理 route group 都要求 `DocLibraryAdmin`。
- auth login/refresh/logout 匿名。
- auth session 要求 `DocLibraryAdmin`。
- `/health`、静态文件和 SPA fallback 匿名。
- 不存在 `/internal/question-bank` route group。

### 11.7 差异检查

```bash
git diff --check
git status --short
```

不得混入其他项目或无关格式化修改。

## 12. 验收标准

全部满足才可报告完成：

1. `start.sh` 不再覆盖 Consul 的 Identity 配置。
2. `start.sh` 只保留 DocLibrary 私有的 Cookie Secure 认证参数。
3. `appsettings.json` 的 Identity 节只保留 localhost Authority fallback。
4. DocLibrary token、refresh、revoke 请求不发送 AppId/AppSecret。
5. 管理员登录、JWT 校验和 HttpOnly Cookie 流程保持不变。
6. 所有 `/internal/question-bank/*` route pattern 不存在。
7. QuestionBank service、models、认证 handler、options、tests 和 helper 已删除。
8. `QuestionBankKey`、`InternalAuth` 和服务密钥请求头在运行时代码与部署配置中无残留。
9. 旧 import-status 和 importable 路径仍不映射。
10. `document_parse_imports` 遗留表不被重新创建，也不自动删除。
11. DocLibrary 后端 build 成功、全量测试 0 failed。
12. DocLibrary 前端生产构建成功。
13. `bash -n start.sh` 成功。
14. 正式文档与最终实现一致。

## 13. 最终汇报要求

实现 Agent 最终必须明确汇报：

- 删除和修改的文件；
- Consul 与 DocLibrary 本地配置的最终分工；
- Identity 登录请求为何不再需要 AppId/AppSecret；
- QuestionBank 接口和密钥已经整体删除；
- 管理员认证是否存在行为变化；
- 后端 build/test、前端 build、脚本检查的真实结果；
- 任何无法执行的 Docker 或真实 Identity 联调及原因；
- 仍需部署方确认的唯一认证配置：
  `DOCLIBRARY_COOKIE_SECURE` 在 HTTPS 环境应设为 `true`。
