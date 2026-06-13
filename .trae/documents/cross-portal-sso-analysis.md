# 跨门户 SSO 分析：user_portal → teacher_portal 免登录跳转

## 一、问题

用户在 `user_portal` 成功登录后，如果该用户同时具有 teacher 权限，直接跳转到 `teacher_portal`，是否还需要重新登录？如果不能免登录，需要如何修改现有系统？

## 二、结论

**当前架构下，必须重新登录。** 存在三个阻断因素，但可以通过基于 RefreshToken 交换的 SSO 方案实现免登录跳转。

---

## 三、当前架构分析

### 3.1 user_portal 认证机制

| 维度 | 实现 |
|------|------|
| 登录方式 | 短信验证码 → `POST /api/auth/sms-login` |
| Token 生成 | 后端调用 Identity gRPC `GetToken(sms, **无 AppId**)` |
| Token 存储 | 前端 localStorage，key = `authToken` |
| Token 验证 | 后端仅 Base64 解码 JWT Payload，**不验签** |
| RefreshToken | 后端从 Identity 获取但**未传给前端**，前端无刷新逻辑 |
| 教师权限 | **无感知**，JWT 中不含 teacher 角色 |

关键代码 — [user_portal/Program.cs:188-196](file:///d:/Code/Ruoyu.Study/src/user_portal/backend/Program.cs#L188-L196)：

```csharp
var grpcRequest = new GetTokenRequest
{
    GrantType = "sms",
    // 注意：没有传 AppId 和 AppSecret
    Sms = new SmsCredential
    {
        Phone = request.Phone,
        Code = request.Code
    }
};
```

### 3.2 teacher_portal 认证机制

| 维度 | 实现 |
|------|------|
| 登录方式 | 短信验证码 → `POST /api/auth/sms-login` |
| Token 生成 | 后端调用 Identity gRPC `GetToken(sms, **带 AppId/AppSecret**)` |
| Token 存储 | 前端 localStorage，key = `teacherAuthToken` |
| Token 验证 | 后端仅 Base64 解码 JWT Payload，**不验签** |
| RefreshToken | 后端从 Identity 获取但**未传给前端**，前端无刷新逻辑 |
| 教师权限 | 登录前查本地 SQLite，登录后依赖 Identity 回调注入 teacher 角色 |

关键代码 — [teacher_portal/Program.cs:105-115](file:///d:/Code/Ruoyu.Study/src/teacher_portal/backend/Program.cs#L105-L115)：

```csharp
var grpcRequest = new GetTokenRequest
{
    GrantType = "sms",
    AppId = configuration["IdentityService:AppId"],       // ← 传了 AppId
    AppSecret = configuration["IdentityService:AppSecret"], // ← 传了 AppSecret
    Sms = new SmsCredential
    {
        Phone = request.Phone,
        Code = request.Code
    }
};
```

### 3.3 Identity 服务 Token 机制

| 维度 | 实现 |
|------|------|
| 签名方式 | RSA-2048 非对称签名（RS256），私钥加密存储在数据库 |
| Issuer | `QuantumZhou.Identity`（全局统一，不区分 AppId） |
| Audience | `QuantumZhou.microservices`（全局统一，不区分 AppId） |
| 签名密钥 | 全局唯一，公钥通过 `/.well-known/jwks` 暴露 |
| Token 差异化 | 通过 Callback 机制：不同 AppId 回调不同业务系统获取不同的 roles/permissions |
| 过期时间 | AccessToken 2 小时，RefreshToken 7 天 |
| 密钥轮换 | 30 天自动轮换 |

**关键发现：不同 AppId 的 Token 可以互相验证**，因为共享相同的 Issuer、Audience 和签名密钥。差异仅在 Claims 内容（通过 Callback 注入的角色/权限不同）。

### 3.4 RefreshToken 跨 AppId 使用

| 检查项 | 状态 |
|--------|------|
| `RefreshTokenEntity` 是否存储 AppId | **否，实体中无此字段** |
| 生成 refresh_token 时是否绑定 AppId | **否** |
| `RefreshTokenValidator` 是否检查 AppId | **否，完全未检查** |
| 无 AppId 的 refresh_token 能否跨 AppId 使用 | **能** |

这意味着：

```
user_portal 登录 → GetToken(sms, 无AppId) → 获得 refresh_token_A
teacher_portal 用 refresh_token_A → GetToken(refresh_token, AppId=teacher, AppSecret=xxx)
→ Identity 验证 refresh_token 通过 + 触发 teacher 回调 → 返回含 teacher 角色的新 JWT
```

**这是实现跨门户 SSO 的技术基础。**

---

## 四、三个阻断因素详解

### 4.1 localStorage 跨域隔离

D1 部署下，两个门户在同一域名的不同路径：

| 门户 | 地址 |
|------|------|
| user_portal | `https://ry.zhoufan.asia/` |
| teacher_portal | `https://ry.zhoufan.asia/teacher/` |

由于两个门户共享同一域名 `ry.zhoufan.asia`，localStorage **并不隔离**——user_portal 存储的 token 可以被 `ry.zhoufan.asia/teacher/` 的页面读取。但 teacher_portal 前端使用的 localStorage key 不同（`teacherAuthToken` vs `authToken`），所以实际上仍无法直接复用 token。

### 4.2 JWT 中缺少 teacher 角色

user_portal 调用 `GetToken` 时不传 AppId/AppSecret，因此 Identity 不触发回调，JWT 中只有基础 Claims（userId、username），**没有 teacher 角色**。

即使 teacher_portal 后端能接受 user_portal 的 JWT，`/api/auth/me` 端点在 JWT 中找不到 teacher 角色时，需要回退查本地数据库。但当前回退逻辑依赖 phone 字段，而 user_portal 的 JWT 中也可能不包含 phone claim。

### 4.3 无跨域 Token 传递机制

两个门户之间没有任何 SSO 机制，无法传递身份凭证。

---

## 五、推荐方案：基于 RefreshToken 交换的 SSO

### 5.1 方案流程

```
┌──────────────────────────────────────────────────────────────────────┐
│ 1. 用户在 user_portal 登录                                           │
│    POST /api/auth/sms-login → GetToken(sms, 无AppId)                │
│    → 获得 JWT(基础claims) + refresh_token                           │
│    → 前端存储 authToken + refreshToken 到 localStorage               │
├──────────────────────────────────────────────────────────────────────┤
│ 2. user_portal 检查教师权限                                          │
│    GET /api/auth/check-teacher → 调用 teacher_portal API            │
│    → 如果是教师，前端显示「进入教师端」按钮                            │
├──────────────────────────────────────────────────────────────────────┤
│ 3. 用户点击「进入教师端」                                             │
│    → 前端创建隐藏表单，POST 到 ry.zhoufan.asia/teacher/api/auth/sso  │
│    → 表单携带 refreshToken                                           │
├──────────────────────────────────────────────────────────────────────┤
│ 4. teacher_portal SSO 端点处理                                       │
│    → 用 refreshToken + AppId/AppSecret 调用 Identity GetToken        │
│    → Identity 验证 refresh_token + 触发回调 → 返回含 teacher 角色的JWT│
│    → 返回 HTML 页面，JS 写入 localStorage 并跳转到主页               │
└──────────────────────────────────────────────────────────────────────┘
```

### 5.2 为什么选择 POST 表单而不是 URL 重定向？

| 方式 | 问题 |
|------|------|
| URL 参数传递 | refresh_token 暴露在 URL 中，会被浏览器历史、服务器日志、Referer 头记录 |
| Cookie 传递 | 跨域 Cookie 需要配置 SameSite=None + Secure，浏览器兼容性复杂 |
| **POST 表单** | **refresh_token 在 POST body 中，不暴露在 URL；跨域 POST 表单不受 CORS 限制；表单提交后由服务端返回 HTML 页面，可以安全地设置 localStorage** |

### 5.3 为什么不用 user_portal 的 JWT 直接访问 teacher_portal？

虽然两个门户的 JWT 共享相同的签名密钥和 Issuer/Audience（理论上可以互相验证），但存在以下问题：

1. user_portal 的 JWT 不含 teacher 角色，teacher_portal 无法确认教师身份
2. 两个门户后端都不验证 JWT 签名，仅做 Base64 解码，安全性不足
3. 即使 teacher_portal 后端通过数据库回退验证教师身份，JWT 本身缺少必要的 Claims

使用 RefreshToken 交换方案，Identity 会为 teacher_portal 重新签发包含 teacher 角色的 JWT，这是最正规的做法。

---

## 六、需要修改的文件清单

### 6.1 user_portal 修改

| 文件 | 修改内容 |
|------|---------|
| `frontend/src/types/index.ts` | `LoginResponse` 增加 `refreshToken` 字段 |
| `frontend/src/composables/useAuth.ts` | 存储 `refreshToken` 到 localStorage；增加 `isTeacher` 状态；增加 `navigateToTeacherPortal()` 方法 |
| `backend/Program.cs` | 登录响应增加返回 `refreshToken`；增加 `GET /api/auth/check-teacher` 端点 |
| `backend/appsettings.json` | 增加 `TeacherPortal:Url` 配置 |
| 前端 UI 组件 | 登录后如果 `isTeacher`，显示「进入教师端」按钮 |

### 6.2 teacher_portal 修改

| 文件 | 修改内容 |
|------|---------|
| `backend/Program.cs` | 增加 `POST /api/auth/sso` 端点；增加 `GET /api/auth/check-teacher` 端点；登录响应增加返回 `refreshToken`；修复 `isTeacher = true` 遗留问题 |
| `frontend/src/types/index.ts` | `LoginResponse` 增加 `refreshToken` 字段 |
| `frontend/src/composables/useAuth.ts` | 存储 `refreshToken` 到 localStorage |
| `backend/appsettings.json` | 增加 `Sso:AllowedOrigins` 配置 |

---

## 七、关键代码设计

### 7.1 teacher_portal `POST /api/auth/sso` 端点（核心）

```csharp
app.MapPost("/api/auth/sso", async (
    HttpContext httpContext,
    AuthGrpcService.AuthGrpcServiceClient authClient,
    TeacherDbService teacherDb,
    IConfiguration configuration,
    ILogger<Program> logger) =>
{
    var refreshToken = httpContext.Request.Form["refreshToken"].ToString();
    if (string.IsNullOrWhiteSpace(refreshToken))
    {
        return Results.BadRequest("Missing refresh token");
    }

    var allowedOrigins = configuration.GetSection("Sso:AllowedOrigins").Get<string[]>()
        ?? ["http://localhost:5173"];
    var origin = httpContext.Request.Headers.Origin.ToString();
    if (!string.IsNullOrWhiteSpace(origin) && !allowedOrigins.Contains(origin))
    {
        return Results.Forbid();
    }

    try
    {
        var grpcRequest = new GetTokenRequest
        {
            GrantType = "refresh_token",
            AppId = configuration["IdentityService:AppId"],
            AppSecret = configuration["IdentityService:AppSecret"],
            RefreshToken = new RefreshTokenCredential
            {
                RefreshToken = refreshToken
            }
        };

        var response = await authClient.GetTokenAsync(grpcRequest);

        if (!response.Success)
        {
            return Results.Content(
                "<html><body><script>" +
                "localStorage.removeItem('teacherAuthToken');" +
                "window.location.href='/?sso=failed';" +
                "</script></body></html>",
                "text/html");
        }

        var isTeacher = response.UserInfo?.Roles.Any(r =>
            string.Equals(r, "teacher", StringComparison.OrdinalIgnoreCase)) ?? false;

        if (!isTeacher)
        {
            return Results.Content(
                "<html><body><script>" +
                "localStorage.removeItem('teacherAuthToken');" +
                "window.location.href='/?sso=no_permission';" +
                "</script></body></html>",
                "text/html");
        }

        var accessToken = response.AccessToken;
        var newRefreshToken = response.RefreshToken;
        var userInfoJson = System.Text.Json.JsonSerializer.Serialize(new
        {
            userId = response.UserInfo?.UserId,
            username = response.UserInfo?.Username,
            phone = "",
            authMethod = response.UserInfo?.AuthMethod,
            roles = response.UserInfo?.Roles.ToList()
        });

        return Results.Content(
            "<html><body><script>" +
            $"localStorage.setItem('teacherAuthToken', '{accessToken}');" +
            $"localStorage.setItem('teacherRefreshToken', '{newRefreshToken}');" +
            $"localStorage.setItem('teacherData', JSON.stringify({{userInfo: {userInfoJson}, isTeacher: true}}));" +
            "window.location.href='/';" +
            "</script></body></html>",
            "text/html");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "SSO token exchange failed");
        return Results.Content(
            "<html><body><script>" +
            "window.location.href='/?sso=error';" +
            "</script></body></html>",
            "text/html");
    }
});
```

### 7.2 teacher_portal `GET /api/auth/check-teacher` 端点

供 user_portal 后端调用，检查某用户是否具有教师权限：

```csharp
app.MapGet("/api/auth/check-teacher", (
    HttpContext httpContext,
    TeacherDbService teacherDb,
    IConfiguration configuration) =>
{
    var adminApiKey = configuration["Admin:ApiKey"];
    if (!httpContext.Request.Headers.TryGetValue("X-Admin-Key", out var key) || key != adminApiKey)
    {
        return Results.Unauthorized();
    }

    var userId = httpContext.Request.Query["userId"].ToString();
    var phone = httpContext.Request.Query["phone"].ToString();

    var isTeacher = false;
    if (!string.IsNullOrWhiteSpace(userId))
        isTeacher = teacherDb.IsTeacherByUserId(userId);
    if (!isTeacher && !string.IsNullOrWhiteSpace(phone))
        isTeacher = teacherDb.IsTeacherByPhone(phone);

    return Results.Ok(new { isTeacher });
});
```

### 7.3 user_portal 前端跳转方法

```typescript
const navigateToTeacherPortal = () => {
  const refreshToken = localStorage.getItem('refreshToken')
  if (!refreshToken) {
    showLogin()
    return
  }

  const teacherPortalUrl = 'https://ry.zhoufan.asia/teacher/api/auth/sso'
  const form = document.createElement('form')
  form.method = 'POST'
  form.action = teacherPortalUrl
  form.style.display = 'none'

  const input = document.createElement('input')
  input.type = 'hidden'
  input.name = 'refreshToken'
  input.value = refreshToken
  form.appendChild(input)

  document.body.appendChild(form)
  form.submit()
}
```

### 7.4 user_portal 后端 `GET /api/auth/check-teacher` 端点

```csharp
app.MapGet("/api/auth/check-teacher", async (
    HttpContext httpContext,
    IConfiguration configuration,
    ILogger<Program> logger) =>
{
    var authHeader = httpContext.Request.Headers.Authorization.ToString();
    if (string.IsNullOrWhiteSpace(authHeader) || !authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
    {
        return Results.Unauthorized();
    }

    var token = authHeader["Bearer ".Length..].Trim();
    // ... 解析 JWT 提取 userId/phone（复用现有 ExtractClaim 逻辑） ...

    var teacherPortalUrl = configuration["TeacherPortal:Url"] ?? "http://localhost:5004";
    var adminApiKey = configuration["TeacherPortal:AdminApiKey"] ?? "";

    using var httpClient = new HttpClient();
    httpClient.DefaultRequestHeaders.Add("X-Admin-Key", adminApiKey);

    var response = await httpClient.GetAsync(
        $"{teacherPortalUrl}/api/auth/check-teacher?userId={userId}&phone={phone}");

    if (response.IsSuccessStatusCode)
    {
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        return Results.Ok(new { isTeacher = result.GetProperty("isTeacher").GetBoolean() });
    }

    return Results.Ok(new { isTeacher = false });
});
```

---

## 八、安全注意事项

| 项目 | 说明 |
|------|------|
| **RefreshToken 单次使用** | Identity 的 refresh_token 使用后即撤销并颁发新的，即使被截获也无法重放 |
| **POST 表单传参** | refresh_token 通过 POST body 传递，不暴露在 URL 中 |
| **SSO 来源限制** | teacher_portal 的 `/api/auth/sso` 应验证 `Origin` 或 `Referer` 头，只接受来自 `ry.zhoufan.asia` 的请求 |
| **check-teacher 鉴权** | teacher_portal 的 `/api/auth/check-teacher` 使用 `X-Admin-Key` 鉴权，防止未授权查询 |
| **RefreshToken 跨 AppId 使用** | 当前 Identity 不绑定 refresh_token 到 AppId，这既是 SSO 的基础，也是一个安全漏洞。建议后续在 Identity 中增加 AppId 绑定 |

---

## 九、已知遗留问题

### 9.1 teacher_portal 登录时 `isTeacher = true` 强制覆盖

[teacher_portal/Program.cs:140-143](file:///d:/Code/Ruoyu.Study/src/teacher_portal/backend/Program.cs#L140-L143)：

```csharp
if (!isTeacher)
{
    logger.LogWarning("Teacher role not found in JWT for phone {Phone}, callback may not be registered", request.Phone);
    isTeacher = true;  // ← 遗留问题：即使 JWT 中没有 teacher 角色，也强制设为 true
}
```

这与"正式方案，没有配置正确就不允许运行"的要求矛盾。如果回调未注册或回调失败，应该拒绝登录而不是放行。**应在实施 SSO 时一并修复。**

### 9.2 两个门户后端均不验证 JWT 签名

user_portal 和 teacher_portal 的后端都仅做 Base64 解码 JWT Payload，不验证签名。这意味着只要 JWT 格式正确，任何伪造的 token 都能通过验证。建议后续引入标准 JWT Bearer 认证中间件。

### 9.3 Identity RefreshToken 不绑定 AppId

`RefreshTokenEntity` 没有 `AppId` 字段，`RefreshTokenValidator` 不检查 AppId。一个不带 AppId 获取的 refresh_token 可以被任何 AppId 使用。虽然这是 SSO 方案的基础，但也是一个安全漏洞。建议后续在 Identity 中增加 AppId 绑定，并增加"无 AppId 的 refresh_token 只能用于无 AppId 的请求"或"允许跨 AppId 但需白名单配置"的逻辑。

---

## 十、实施优先级

| 优先级 | 任务 | 说明 |
|--------|------|------|
| P0 | 修复 `isTeacher = true` 强制覆盖 | 安全问题，应立即修复 |
| P1 | user_portal 前端存储 refreshToken | SSO 的前提条件 |
| P1 | teacher_portal 增加 `POST /api/auth/sso` 端点 | SSO 的核心逻辑 |
| P1 | user_portal 增加 `GET /api/auth/check-teacher` | 判断是否显示「进入教师端」按钮 |
| P2 | user_portal 前端增加「进入教师端」按钮 | 用户体验优化 |
| P3 | 引入标准 JWT Bearer 认证中间件 | 安全加固 |
| P3 | Identity RefreshToken 绑定 AppId | 安全加固（需同步修改 SSO 逻辑） |
