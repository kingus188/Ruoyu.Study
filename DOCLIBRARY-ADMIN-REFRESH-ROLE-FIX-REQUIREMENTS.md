# Identity Bootstrap 管理员刷新保留 `role=admin` 实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use
> `superpowers:subagent-driven-development` (recommended) or
> `superpowers:executing-plans` to implement this plan task-by-task. Steps use
> checkbox (`- [ ]`) syntax for tracking.

**Goal:** 修复 Identity bootstrap 管理员使用 Refresh Token 换票后丢失
`role=admin` 的问题，确保 DocLibrary 管理后台在 Access Token 到期后可以继续
自动刷新会话，同时不允许普通用户通过伪造请求字段获得管理员角色。

**Architecture:** 管理员身份必须根据 Identity 已验证出的账户确定，不能根据
refresh 请求中由客户端提供的 `username` 确定。密码登录继续保持现有
bootstrap 用户名匹配语义；refresh grant 根据 Refresh Token 已验证出的
`AccountEntity.Id` 与 `AdminBootstrap:Username` 对应的密码账户 ID 比较。
DocLibrary 继续只提交 Refresh Token，并继续对新 Access Token执行完整 JWT 和
`role=admin` 校验。

**Tech Stack:** .NET 8、ASP.NET Core Web API、EF Core 8、xUnit、Moq、
QuantumZhou.Identity、DocLibrary HttpOnly Cookie/JWT 会话。

## Global Constraints

- 必须先更新正式文档，再修改实现代码。
- 不得让 DocLibrary 在 refresh 请求中补传用户名。
- 不得信任 refresh 请求体中的 `username`、角色或其他客户端身份声明。
- 不修改 `AdminBootstrap` 默认账户植入逻辑、密码来源或数据库结构。
- 不恢复 DocLibrary AppId/AppSecret、QuestionBankKey 或 internal API。
- 不改变普通用户、SMS、微信用户的现有角色边界。
- 不在日志、响应或测试输出中记录密码、Access Token、Refresh Token、
  Cookie 或 AppSecret。
- 不引入新的 NuGet 或 npm 依赖。
- 所有新增注释、日志和异常消息使用英文。

---

## 1. 问题说明

### 1.1 当前调用链

管理员首次登录：

```text
DocLibrary
  -> POST Identity /api/auth/token
     { grantType: "password", username, password }
  -> Identity 验证密码
  -> Identity 根据 request.Username 注入 role=admin
  -> DocLibrary 验证 JWT 和 role=admin
  -> 写入 Access/Refresh HttpOnly Cookie
```

Access Token 到期后的刷新：

```text
DocLibrary
  -> POST Identity /api/auth/token
     { grantType: "refresh_token", refreshToken }
  -> Identity 根据 Refresh Token 找到 AccountEntity
  -> 当前 request.Username 为空
  -> 当前 InjectBootstrapAdminRole 直接返回
  -> 新 JWT 不包含 role=admin
  -> DocLibrary 拒绝新 JWT、清理 Cookie并返回 401
```

### 1.2 代码证据

Identity 当前在以下位置调用 bootstrap 管理员角色注入：

```text
src/services/QuantumZhou.Identity/backend/Host/Controllers/AuthController.cs
```

当前实现使用：

```csharp
InjectBootstrapAdminRole(request, claims);
```

并在 `request.Username` 为空时直接返回：

```csharp
if (string.IsNullOrWhiteSpace(request.Username))
{
    return;
}
```

源码注释也明确说明该逻辑当前只对 password grant 生效。

DocLibrary 的 refresh 请求位于：

```text
src/services/ruoyu.doclibrary/src/Host/Authentication/IdentityAuthenticationService.cs
```

它正确地只发送：

```json
{
  "grantType": "refresh_token",
  "refreshToken": "<refresh-token>"
}
```

不得通过给该请求增加 `username` 来规避问题。

### 1.3 为什么现有测试没有发现

DocLibrary 测试：

```text
src/services/ruoyu.doclibrary/src/Tests/
Ruoyu.Study.DocLibrary.Tests/Authentication/AdminAuthEndpointsTests.cs
```

测试 `Refresh_ValidAdmin_RotatesBothCookies` 使用 Mock 直接返回
`isAdministrator: true` 的验证结果。它证明 DocLibrary 能处理一个已经包含
`role=admin` 的刷新 Token，但没有证明真实 Identity 会签发这样的 Token。

这是跨服务契约缺口，不是 DocLibrary Token 校验器的问题。

---

## 2. 必须实现的行为

| 场景 | 预期结果 |
|------|----------|
| Bootstrap 管理员密码登录 | JWT 包含且只包含一个 `role=admin` |
| Bootstrap 管理员使用其 Refresh Token 刷新 | 新 JWT 继续包含且只包含一个 `role=admin` |
| 普通账户使用自己的 Refresh Token 刷新 | 新 JWT 不包含 bootstrap `role=admin` |
| 普通账户 Refresh Token 请求附带 `username=admin` | 仍不能获得 `role=admin` |
| Bootstrap 管理员通过 SMS/微信登录 | 保持当前行为，不因本次修改自动获得 bootstrap admin 角色 |
| `AdminBootstrap:Username` 为空 | 不执行 bootstrap admin 角色注入 |
| Callback 已返回 `role=admin` | 不重复添加管理员角色 |
| DocLibrary 刷新得到无 admin 角色 Token | 继续返回 401 并清除 Cookie |

关键安全原则：

```text
refresh_token -> 已验证 AccountEntity -> bootstrap 账户 ID 比较 -> role=admin
```

禁止使用：

```text
refresh 请求中的 username -> role=admin
```

---

## 3. 建议实现方案

### 3.1 复用现有仓储

Identity 已存在：

```text
src/services/QuantumZhou.Identity/backend/Database/Repositories/
IAccountRepository.cs
```

以及方法：

```csharp
Task<AccountEntity?> GetByPasswordCredentialUsernameAsync(string username);
```

本次直接复用该方法，不新增数据库表、字段、迁移或重复仓储接口。

### 3.2 角色判断规则

将当前同步方法：

```csharp
InjectBootstrapAdminRole(TokenRequest request, List<Claim> claims)
```

改为异步方法，并同时接收已经通过 Validator 验证的账户：

```csharp
private async Task InjectBootstrapAdminRoleAsync(
    TokenRequest request,
    AccountEntity authenticatedAccount,
    List<Claim> claims)
```

目标逻辑：

```csharp
private async Task InjectBootstrapAdminRoleAsync(
    TokenRequest request,
    AccountEntity authenticatedAccount,
    List<Claim> claims)
{
    var bootstrapUsername = _adminBootstrapOptions.Username;
    if (string.IsNullOrWhiteSpace(bootstrapUsername))
    {
        return;
    }

    var isBootstrapAdmin = false;

    if (request.GrantType == IdentityConstants.GrantTypePassword)
    {
        isBootstrapAdmin =
            !string.IsNullOrWhiteSpace(request.Username)
            && string.Equals(
                request.Username.Trim(),
                bootstrapUsername.Trim(),
                StringComparison.OrdinalIgnoreCase);
    }
    else if (request.GrantType == IdentityConstants.GrantTypeRefreshToken)
    {
        var bootstrapAccount =
            await _accountRepository.GetByPasswordCredentialUsernameAsync(
                bootstrapUsername.Trim());

        isBootstrapAdmin =
            bootstrapAccount != null
            && bootstrapAccount.Id == authenticatedAccount.Id;
    }

    if (!isBootstrapAdmin)
    {
        return;
    }

    if (claims.Any(claim =>
            claim.Type == ClaimTypes.Role
            && string.Equals(
                claim.Value,
                "admin",
                StringComparison.OrdinalIgnoreCase)))
    {
        return;
    }

    claims.Add(new Claim(ClaimTypes.Role, "admin"));
    _logger.LogInformation(
        "Injected bootstrap admin role for account {AccountId}",
        authenticatedAccount.Id);
}
```

调用位置保持在 callback claim 合并之后、JWT 签名前：

```csharp
await InjectBootstrapAdminRoleAsync(request, account, claims);
```

这样可以：

- 保持现有密码登录的大小写不敏感行为；
- refresh grant 不依赖客户端用户名；
- SMS/微信 grant 不进入 bootstrap admin 分支；
- callback 已提供 admin 时继续去重；
- 不改变 JWT 签名、issuer、audience、有效期或 Refresh Token 轮换逻辑。

### 3.3 Controller 依赖

在 `AuthController` 中增加：

```csharp
private readonly IAccountRepository _accountRepository;
```

构造函数增加：

```csharp
IAccountRepository accountRepository
```

并赋值：

```csharp
_accountRepository = accountRepository;
```

生产 DI 已注册 `IAccountRepository`，不得为此再增加第二套注册。

所有直接调用 `new AuthController(...)` 的测试必须同步传入
`Mock<IAccountRepository>.Object`。

---

## 4. 文件修改范围

### 必须修改的正式文档

```text
src/services/QuantumZhou.Identity/docs/modules/Auth/GetToken/01-FEATURE.md
src/services/QuantumZhou.Identity/docs/modules/Auth/GetToken/02-SPEC.md
src/services/QuantumZhou.Identity/docs/modules/Auth/GetToken/03-DESIGN.md
src/services/QuantumZhou.Identity/docs/modules/Auth/GetToken/04-TASKS.md
src/services/QuantumZhou.Identity/docs/modules/Auth/GetToken/05-TESTS.md
src/services/QuantumZhou.Identity/docs/development/Configuration.md
src/services/QuantumZhou.Identity/docs/development/Deployment.md
src/services/QuantumZhou.Identity/docs/development/Verification.md
```

文档必须明确：

- Bootstrap 管理员密码登录时获得 `role=admin`。
- 该账户使用有效 Refresh Token 换票时继续获得 `role=admin`。
- refresh 身份判断基于已经验证的账户 ID，不基于请求用户名。
- SMS/微信 grant 不因本次修改自动触发 bootstrap admin 注入。
- `/api/auth/token` 的 AppId/AppSecret 是可选网关凭据；DocLibrary 不使用它们。
- Callback 注册等明确要求 AppId/AppSecret 的端点保持原要求。

DocLibrary 的正式规格已经要求 refresh 后重新验证 `role=admin`。实现 Agent
应复核以下文档；只有在表述仍不完整时才补充，不复制 Identity 内部实现细节：

```text
src/services/ruoyu.doclibrary/docs/modules/AdminAuthentication/02-SPEC.md
src/services/ruoyu.doclibrary/docs/modules/AdminAuthentication/03-DESIGN.md
src/services/ruoyu.doclibrary/docs/modules/AdminAuthentication/05-TESTS.md
src/services/ruoyu.doclibrary/docs/development/verification.md
```

### 必须修改的实现

```text
src/services/QuantumZhou.Identity/backend/Host/Controllers/AuthController.cs
```

### 必须修改的测试

```text
src/services/QuantumZhou.Identity/backend/Tests/unit/
Host/Controllers/AuthControllerTests.cs
```

### 原则上不应修改

```text
src/services/ruoyu.doclibrary/src/Host/Authentication/
IdentityAuthenticationService.cs

src/services/ruoyu.doclibrary/src/Host/Authentication/
AdminAuthEndpoints.cs

src/services/QuantumZhou.Identity/backend/Domain/Validators/
RefreshTokenValidator.cs

src/services/QuantumZhou.Identity/backend/Database/
```

如果实施时发现必须修改这些文件，应先给出代码证据并更新正式设计文档，不能
通过扩大请求体、降低 DocLibrary 管理员校验或新增数据库字段来绕过问题。

---

## 5. 实施任务

### Task 1：先更新 Identity 正式文档

**Files:**

- Modify:
  `src/services/QuantumZhou.Identity/docs/modules/Auth/GetToken/01-FEATURE.md`
- Modify:
  `src/services/QuantumZhou.Identity/docs/modules/Auth/GetToken/02-SPEC.md`
- Modify:
  `src/services/QuantumZhou.Identity/docs/modules/Auth/GetToken/03-DESIGN.md`
- Modify:
  `src/services/QuantumZhou.Identity/docs/modules/Auth/GetToken/04-TASKS.md`
- Modify:
  `src/services/QuantumZhou.Identity/docs/modules/Auth/GetToken/05-TESTS.md`
- Modify:
  `src/services/QuantumZhou.Identity/docs/development/Configuration.md`
- Modify:
  `src/services/QuantumZhou.Identity/docs/development/Deployment.md`
- Modify:
  `src/services/QuantumZhou.Identity/docs/development/Verification.md`

**Interfaces:**

- Consumes: 当前 `AdminBootstrap:Username` 和 refresh_token grant 契约。
- Produces: password/refresh 角色保持规则的权威文档。

- [ ] **Step 1：修改 GetToken 功能和规格**

增加验收条件：

```text
当 refresh_token 对应的已验证账户是 AdminBootstrap:Username 对应账户时，
新 JWT 必须继续包含 role=admin。
```

明确普通账户即使在请求体中附带 `username=admin` 也不能获得管理员角色。

- [ ] **Step 2：修改设计文档**

把“仅 password grant 触发”改为：

```text
password grant:
  使用已经成功验证的登录用户名匹配 bootstrap 配置。

refresh_token grant:
  使用 RefreshTokenValidator 返回的 AccountEntity.Id，
  与 bootstrap 用户名对应的账户 ID 比较。

sms/wechat_code grant:
  不触发 bootstrap admin 注入。
```

- [ ] **Step 3：修改测试和验证文档**

增加 bootstrap 管理员登录后刷新仍保留 admin 角色的验证流程。不得要求
DocLibrary 配置或发送 AppId/AppSecret。

- [ ] **Step 4：提交文档**

```bash
git add -- \
  src/services/QuantumZhou.Identity/docs/modules/Auth/GetToken/01-FEATURE.md \
  src/services/QuantumZhou.Identity/docs/modules/Auth/GetToken/02-SPEC.md \
  src/services/QuantumZhou.Identity/docs/modules/Auth/GetToken/03-DESIGN.md \
  src/services/QuantumZhou.Identity/docs/modules/Auth/GetToken/04-TASKS.md \
  src/services/QuantumZhou.Identity/docs/modules/Auth/GetToken/05-TESTS.md \
  src/services/QuantumZhou.Identity/docs/development/Configuration.md \
  src/services/QuantumZhou.Identity/docs/development/Deployment.md \
  src/services/QuantumZhou.Identity/docs/development/Verification.md
git commit -m "docs(identity): specify bootstrap admin refresh role"
```

只添加真实修改过的 DocLibrary 文档；没有变化的文件不要为了形成 diff 而改写。

### Task 2：先写失败测试

**Files:**

- Modify:
  `src/services/QuantumZhou.Identity/backend/Tests/unit/Host/Controllers/AuthControllerTests.cs`

**Interfaces:**

- Consumes:
  `IAccountRepository.GetByPasswordCredentialUsernameAsync(string username)`
- Produces: refresh 后管理员角色保持和普通账户不可提权的回归测试。

- [ ] **Step 1：给测试夹具增加账户仓储 Mock**

增加：

```csharp
private readonly Mock<IAccountRepository> _accountRepositoryMock;
```

在构造函数初始化：

```csharp
_accountRepositoryMock = new Mock<IAccountRepository>();
```

所有 `AuthController` 构造调用都传入：

```csharp
_accountRepositoryMock.Object
```

- [ ] **Step 2：增加 bootstrap 管理员 refresh 测试**

测试名：

```csharp
BootstrapAdminRefresh_PreservesAdminRoleWithoutUsername
```

测试必须满足：

```text
Given:
  AdminBootstrap:Username = "admin"
  refresh validator 返回 bootstrapAccount
  account repository 查询 "admin" 返回同一个 bootstrapAccount
  request.GrantType = "refresh_token"
  request.RefreshToken 有值
  request.Username 未设置

When:
  调用 AuthController.GetToken

Then:
  response.Success = true
  生成 JWT 的 claims 包含且只包含一个 role=admin
```

- [ ] **Step 3：增加伪造用户名不可提权测试**

测试名：

```csharp
RegularUserRefresh_WithBootstrapUsername_DoesNotReceiveAdminRole
```

测试必须满足：

```text
Given:
  refresh validator 返回 regularAccount
  bootstrap username 对应 bootstrapAccount
  regularAccount.Id != bootstrapAccount.Id
  refresh 请求恶意附带 Username = "admin"

When:
  调用 AuthController.GetToken

Then:
  response.Success = true
  生成 JWT 的 claims 不包含 role=admin
```

- [ ] **Step 4：保留非目标 grant 边界测试**

至少保留现有 password、空配置、大小写和去重测试。增加或调整测试以证明
SMS/微信 grant 不因账户恰好是 bootstrap account 而自动获得管理员角色。

- [ ] **Step 5：运行聚焦测试并确认先失败**

```bash
cd src/services/QuantumZhou.Identity/backend
dotnet test Tests/unit/QuantumZhou.Identity.Tests.csproj \
  --configuration Release \
  --filter "FullyQualifiedName~AuthControllerTests"
```

实现修改前，`BootstrapAdminRefresh_PreservesAdminRoleWithoutUsername` 应失败，
原因是生成的 claims 缺少 `role=admin`。必须保存这一红灯证据，不得先改实现
再补测试。

- [ ] **Step 6：保留失败测试并继续实现**

记录聚焦测试的失败用例和失败原因，但不要单独提交一个测试失败的中间状态。
Task 3 完成绿灯后，将测试与对应实现放在同一个可用提交中。

### Task 3：实现基于账户身份的 refresh 角色保持

**Files:**

- Modify:
  `src/services/QuantumZhou.Identity/backend/Host/Controllers/AuthController.cs`
- Test:
  `src/services/QuantumZhou.Identity/backend/Tests/unit/Host/Controllers/AuthControllerTests.cs`

**Interfaces:**

- Consumes:
  `IAccountRepository.GetByPasswordCredentialUsernameAsync(string username)`
- Produces:
  `InjectBootstrapAdminRoleAsync(TokenRequest, AccountEntity, List<Claim>)`

- [ ] **Step 1：注入 IAccountRepository**

增加字段、构造参数和赋值，并修复全部直接构造 `AuthController` 的测试。

- [ ] **Step 2：替换角色注入方法**

按第 3.2 节目标代码实现
`InjectBootstrapAdminRoleAsync`。refresh 分支必须比较账户 ID；不得读取
refresh 请求中的用户名作为管理员判据。

- [ ] **Step 3：在 JWT 签名前等待角色解析**

把：

```csharp
InjectBootstrapAdminRole(request, claims);
```

替换为：

```csharp
await InjectBootstrapAdminRoleAsync(request, account, claims);
```

调用仍位于 callback claim 合并之后、`GenerateJwtToken` 之前。

- [ ] **Step 4：运行聚焦测试并确认通过**

```bash
cd src/services/QuantumZhou.Identity/backend
dotnet test Tests/unit/QuantumZhou.Identity.Tests.csproj \
  --configuration Release \
  --filter "FullyQualifiedName~AuthControllerTests"
```

预期：包括新增 refresh 安全测试在内全部通过。

- [ ] **Step 5：提交实现**

```bash
git add src/services/QuantumZhou.Identity/backend/Host/Controllers/AuthController.cs
git add src/services/QuantumZhou.Identity/backend/Tests/unit/Host/Controllers/AuthControllerTests.cs
git commit -m "fix(identity): preserve bootstrap admin role on refresh"
```

### Task 4：验证 DocLibrary 契约没有被放宽

**Files:**

- Verify:
  `src/services/ruoyu.doclibrary/src/Host/Authentication/IdentityAuthenticationService.cs`
- Verify:
  `src/services/ruoyu.doclibrary/src/Host/Authentication/AdminAuthEndpoints.cs`
- Verify:
  `src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/Authentication/AdminAuthEndpointsTests.cs`

**Interfaces:**

- Consumes: Identity 刷新后继续包含 `role=admin` 的 JWT。
- Produces: 不改变 DocLibrary refresh 请求和管理员校验边界。

- [ ] **Step 1：确认 refresh 请求未增加用户名**

保持：

```csharp
new IdentityTokenRequest(
    "refresh_token",
    RefreshToken: refreshToken)
```

- [ ] **Step 2：确认 refresh 后仍进行管理员校验**

保持：

```csharp
if (!validated.IsAdministrator)
{
    ClearCookies(context.Response, options);
    return Unauthorized("Authentication is required.");
}
```

- [ ] **Step 3：确认无 AppId/AppSecret 回归**

```bash
rg -n \
  "X-Admin-AppId|X-Admin-AppSecret|AppId|AppSecret" \
  src/services/ruoyu.doclibrary/src/Host/Authentication \
  -g "*.cs"
```

预期：DocLibrary Identity 请求实现中无 AppId/AppSecret 请求头或配置逻辑。

---

## 6. 完整验证要求

### 6.1 Identity 构建

```bash
cd src/services/QuantumZhou.Identity/backend
dotnet build QuantumZhou.Identity.sln --configuration Release
```

预期：

- exit code 0；
- 0 个编译错误；
- 不新增 warning。

### 6.2 Identity 单元测试

```bash
cd src/services/QuantumZhou.Identity/backend
dotnet test Tests/unit/QuantumZhou.Identity.Tests.csproj \
  --configuration Release
```

预期：0 failed。

### 6.3 DocLibrary 认证回归

```bash
cd src/services/ruoyu.doclibrary/src
dotnet test Tests/Ruoyu.Study.DocLibrary.Tests/Ruoyu.Study.DocLibrary.Tests.csproj \
  --configuration Release \
  --filter "FullyQualifiedName~Authentication"
```

预期：

- 0 failed；
- 管理员 refresh 仍要求新 JWT 包含 admin 角色；
- 普通用户和无效 Token 仍被拒绝；
- DocLibrary refresh 请求仍只发送 Refresh Token。

### 6.4 静态安全扫描

确认 DocLibrary 没有重新引入 App 凭据：

```bash
rg -n \
  "IdentityService__AppId|IdentityService__AppSecret|X-Admin-AppId|X-Admin-AppSecret" \
  src/services/ruoyu.doclibrary \
  -g "*.cs" -g "*.json" -g "*.sh" \
  -g "!bin" -g "!obj"
```

预期：无输出。

确认客户端不能通过 refresh 请求用户名决定管理员身份：

```bash
rg -n -C 6 \
  "InjectBootstrapAdminRole|GrantTypeRefreshToken|request.Username" \
  src/services/QuantumZhou.Identity/backend/Host/Controllers/AuthController.cs
```

人工核对：

- password 分支可以比较已经过密码验证的请求用户名；
- refresh 分支只能比较 `authenticatedAccount.Id`；
- refresh 分支不得根据 `request.Username` 授予角色；
- SMS/微信分支不执行 bootstrap admin 注入。

### 6.5 可行时执行真实联调

使用 Identity 的 bootstrap 管理员完成：

```text
1. password grant 登录；
2. 解码并确认第一个 Access Token 包含 role=admin；
3. 使用返回的 Refresh Token执行 refresh_token grant；
4. 解码并确认第二个 Access Token仍包含 role=admin；
5. 使用第二个 Access Token或 DocLibrary Cookie访问管理 API；
6. 确认返回 200；
7. 使用普通账户 Refresh Token重复验证；
8. 确认普通账户 Token不包含 role=admin，访问 DocLibrary 返回 403。
```

真实 Token、密码和 Cookie不得写入文档、日志或提交记录。

### 6.6 差异检查

```bash
git diff --check
git status --short
```

不得混入 QuestionBank 接口恢复、DocLibrary AppId/AppSecret 恢复、数据库迁移、
前端改动或其他服务的无关格式化。

---

## 7. 验收标准

以下条件全部满足才可报告完成：

1. Identity bootstrap 管理员密码登录后的 JWT 包含 `role=admin`。
2. 同一管理员账户使用 Refresh Token 换票后的新 JWT 仍包含 `role=admin`。
3. Bootstrap 管理员角色在 JWT claims 中不重复。
4. Refresh 管理员判断使用已经验证的 `AccountEntity.Id`。
5. 普通账户即使在 refresh 请求中附带 `username=admin` 也不能提权。
6. SMS 和微信 grant 的 bootstrap 角色行为没有被扩大。
7. `AdminBootstrap:Username` 为空时不注入管理员角色。
8. DocLibrary refresh 请求仍只包含 `grantType` 和 `refreshToken`。
9. DocLibrary 仍完整校验新 Access Token 的签名、issuer、audience、有效期和
   `role=admin`。
10. DocLibrary 不重新引入 AppId/AppSecret。
11. 不修改数据库结构和管理员植入逻辑。
12. Identity 聚焦测试、Identity 全量单元测试和 DocLibrary 认证测试均为
    0 failed。
13. Identity Release 构建成功且不新增 warning。
14. 正式文档与最终代码一致。

---

## 8. 明确禁止的错误修复

不得采用以下方案：

### 8.1 DocLibrary 在 refresh 时发送管理员用户名

错误示例：

```json
{
  "grantType": "refresh_token",
  "refreshToken": "...",
  "username": "admin"
}
```

原因：用户名由客户端控制，普通用户可伪造该字段尝试提权。

### 8.2 DocLibrary 跳过刷新后的管理员校验

不得因为 Refresh Token来自既有 Cookie 就跳过 `role=admin` 校验。Refresh
Token 泄漏、账户禁用或角色变化都要求重新验证新 Access Token。

### 8.3 把 admin 角色永久写入 Refresh Token 请求

不得在请求体、Cookie 明文元数据或客户端状态中保存
`isAdmin=true`、`role=admin` 等可伪造标志。

### 8.4 恢复 AppId/AppSecret 作为补丁

AppId/AppSecret 代表应用网关身份，不能证明 Refresh Token 对应的用户是
bootstrap 管理员，也不能替代账户级角色判断。

### 8.5 通过昵称、显示名或 JWT 未验证内容识别管理员

管理员识别只能基于：

```text
AdminBootstrap:Username
  -> Identity 密码凭据仓储
  -> bootstrap AccountId
  -> 已验证的 AccountEntity.Id
```

不得使用 `Nickname`、`displayName`、请求用户名或未验证 JWT payload。

---

## 9. 最终汇报要求

实现 Agent 最终必须明确汇报：

- 修改的 Identity 正式文档；
- `AuthController` 如何从 refresh 对应账户识别 bootstrap 管理员；
- 为什么没有让 DocLibrary 补传用户名；
- 普通账户伪造 `username=admin` 的测试结果；
- password、refresh、SMS、微信四类 grant 的最终角色行为；
- Identity 聚焦测试、全量测试、Release 构建和 DocLibrary 认证测试的真实结果；
- 是否执行了真实 Identity + DocLibrary refresh 联调；
- 任何未执行验证及具体原因；
- 确认没有恢复 AppId/AppSecret、QuestionBank 接口或数据库迁移。
