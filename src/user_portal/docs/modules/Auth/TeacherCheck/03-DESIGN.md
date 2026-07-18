# 教师身份检查 — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
backend/
├── Controllers/
│   └── AuthController.cs          # check-teacher, teacher-portal-config
└── Program.cs                     # TeacherPortal 配置节注册
```

## 关键接口签名和数据结构定义

```csharp
// AuthController.cs
[HttpGet("check-teacher")]
Task<IActionResult> CheckTeacher();

[HttpGet("teacher-portal-config")] [AllowAnonymous]
IActionResult GetTeacherPortalConfig();

// 配置节（AdminApiKey 已移除，改为透传调用方 JWT）
"TeacherPortal": {
    "Url": "http://localhost:5004",                  // 内部 URL：用于 user_portal 后端 → teacher_portal 后端的服务间 HTTP 调用（CheckTeacher）
    "PublicUrl": "",                                  // 公开 URL：返回给前端构造跨源 SSO 表单 POST（生产环境必须配置，如 https://ry.zhoufan.asia）
    "SsoPath": "/api/auth/sso"
}
```

`GetTeacherPortalConfig` 实现必须读取 `TeacherPortal:PublicUrl` 配置并原样返回 `url` 字段，**禁止硬编码为空字符串**，**禁止返回内部 URL `TeacherPortal:Url`**：

```csharp
[HttpGet("teacher-portal-config")]
[AllowAnonymous]
public IActionResult GetTeacherPortalConfig()
{
    // PublicUrl is the browser-facing URL (e.g. https://ry.zhoufan.asia) used for
    // cross-origin SSO form POST. Falls back to empty string for local dev, where the
    // frontend uses a relative "/teacher{ ssoPath }" path via the vite proxy.
    // Do NOT return TeacherPortal:Url here — it is the internal docker-network URL
    // (e.g. http://ruoyu-teacher-portal-api:5004) which the browser cannot resolve.
    var url = _configuration["TeacherPortal:PublicUrl"] ?? string.Empty;
    var ssoPath = _configuration["TeacherPortal:SsoPath"] ?? "/api/auth/sso";
    return Ok(new { url, ssoPath });
}
```

## 依赖的数据库表/字段/索引

无。本服务不拥有数据库。

## 数据流/调用链

```
GET /api/auth/check-teacher
  → AuthController.CheckTeacher()
    → 从 JWT Claims 提取 userId, phone
    → 透传调用方 Authorization: Bearer 头
    → HTTP GET {TeacherPortal}/api/auth/check-teacher?userId=...&phone=...
       (Header: Authorization: Bearer {user's JWT})
    → Teacher Portal 以 [Authorize] 校验任意已认证用户
    → 返回 { isTeacher: bool }

GET /api/auth/teacher-portal-config
  → AuthController.GetTeacherPortalConfig()
    → 读取 TeacherPortal:PublicUrl（公开 URL）与 TeacherPortal:SsoPath 配置
    → 返回 { url = PublicUrl, ssoPath }
    → 前端拿到非空 url 后构造跨源表单 POST：
        form.action = `${url}${ssoPath}`
        form.method = 'POST'
        hidden input: refreshToken
        form.submit()  // 浏览器真实导航到 Teacher Portal 源
    → Teacher Portal SSO 端点返回 HTML（含 localStorage.setItem 脚本）
    → HTML 在 Teacher Portal 源下执行，写入 teacherAuthToken/teacherRefreshToken
    → window.location.href = redirectUrl（Teacher Portal 主页，已登录态）
```

## 关键设计决策和取舍理由

1. **使用 HTTP 而非 gRPC 调用 Teacher Portal**：Teacher Portal 是独立服务，可能使用不同技术栈，HTTP 是更通用的集成方式。
2. **透传调用方 JWT（替代 X-Admin-Key）**：不再使用静态共享密钥 `TeacherPortal:AdminApiKey`，改为透传调用方自身的 `Authorization: Bearer` 头。Teacher Portal 的 `check-teacher` 改为 `[Authorize]`，接受任意已认证用户。
3. **使用 IHttpClientFactory 创建 HttpClient**：已从 `new HttpClient()` 改为通过 DI 注入 `IHttpClientFactory.CreateClient("TeacherPortal")`，避免 TCP 端口耗尽（TIME_WAIT 积累）和 DNS 刷新失效问题。命名客户端 "TeacherPortal" 在 Program.cs 中注册，配置了 BaseAddress 和 3 秒超时。
4. **`teacher-portal-config` 必须返回公开绝对 URL（跨源 SSO 关键）**：`url` 字段必须返回 `TeacherPortal:PublicUrl` 配置的原值（公开 URL），不得硬编码为空，也不得返回 `TeacherPortal:Url`（内部 docker URL）。若返回空或相对路径，前端将退化为相对路径 `/teacher/api/auth/sso`，表单 POST 仍在 user_portal 源执行，导致：
   - SSO 响应 HTML 中的 `localStorage.setItem('teacherAuthToken', ...)` 写入 **user_portal 的 localStorage**（按源隔离），Teacher Portal 永远读不到。
   - `window.location.href = redirectUrl` 即使跳到 Teacher Portal，也无 token 可读，被迫回到登录页。
   - 通过 vite 代理或外层 nginx 代理 `/teacher/` 前缀只能让请求"打到"Teacher Portal 后端，但浏览器源仍是 user_portal，无法解决 localStorage 隔离问题。**必须跨源导航**才能让响应 HTML 在 Teacher Portal 源下执行。
5. **内部 URL 与公开 URL 分离**：`TeacherPortal:Url` 是 user_portal 后端调用 teacher_portal 后端的服务间 HTTP 地址（如 `http://ruoyu-teacher-portal-api:5004`，docker 网络主机名），浏览器无法解析。`TeacherPortal:PublicUrl` 是返回给前端用于跨源 SSO 表单 POST 的公开 URL（如 `https://ry.zhoufan.asia`）。两者必须分开配置，不能混用。
6. **生产环境配置覆盖**：`appsettings.json` 中 `TeacherPortal:Url = "http://localhost:5004"` 用于本地开发服务间调用。生产环境必须通过 Consul KV 或环境变量覆盖：
   - `TeacherPortal:Url`（或 `TeacherPortal__Url`）：覆盖为 docker 网络内部 URL，如 `http://ruoyu-teacher-portal-api:5004`
   - `TeacherPortal:PublicUrl`（或 `TeacherPortal__PublicUrl`）：覆盖为 Teacher Portal 的公开 URL，如 `https://ry.zhoufan.asia`（若 Teacher Portal 部署在根路径）或 `https://ry.zhoufan.asia/teacher`（若部署在子路径，注意 SSO 端点的实际访问路径需匹配）。前端构造的 SSO URL 是 `${url}${ssoPath}`，因此 `PublicUrl` 不应以 `/` 结尾，`ssoPath` 必须以 `/` 开头。
7. **退化模式（`PublicUrl` 为空）**：仅用于本地开发，前端构造 `/teacher${ssoPath}` 相对路径，依赖 vite 代理（`vite.config.ts` 中 `/teacher` → `http://localhost:5004`）。此模式在浏览器源层面无法实现真正的跨源 SSO，仅用于调试 SSO 端点逻辑；正式部署禁止使用。
