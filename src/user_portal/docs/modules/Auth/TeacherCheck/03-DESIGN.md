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
    "Url": "http://localhost:5004",    // 内部 URL：用于 user_portal 后端 → teacher_portal 后端的服务间 HTTP 调用（CheckTeacher）
    "SsoPath": "/api/auth/sso"
}
```

`GetTeacherPortalConfig` 实现固定返回 `url = ""`，前端基于当前 host 用相对路径构造表单 POST：

```csharp
[HttpGet("teacher-portal-config")]
[AllowAnonymous]
public IActionResult GetTeacherPortalConfig()
{
    // url is intentionally empty: user_portal and teacher_portal are deployed under the
    // same domain (e.g. https://ry.zhoufan.asia) with teacher_portal at the /teacher/ path
    // prefix. The frontend builds a relative "/teacher{ ssoPath }" form action, which the
    // browser resolves against the current origin. Same-origin → localStorage is shared,
    // so SSO response HTML's localStorage.setItem('teacherAuthToken', ...) is readable by
    // teacher_portal. Changing the deployment domain requires NO config update.
    var ssoPath = _configuration["TeacherPortal:SsoPath"] ?? "/api/auth/sso";
    return Ok(new { url = "", ssoPath });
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
    → 读取 TeacherPortal:SsoPath 配置
    → 返回 { url = "", ssoPath }
    → 前端拿到空 url 后构造相对路径表单 POST：
        form.action = `/teacher${ssoPath}`
        form.method = 'POST'
        hidden input: refreshToken
        form.submit()  // 浏览器基于当前 host 解析为 ${origin}/teacher${ssoPath}
    → Teacher Portal SSO 端点返回 HTML（含 localStorage.setItem 脚本）
    → HTML 在当前源执行（user_portal 与 teacher_portal 同域同源），写入 teacherAuthToken/teacherRefreshToken
    → window.location.href = redirectUrl（Teacher Portal 主页，已登录态）
```

## 关键设计决策和取舍理由

1. **使用 HTTP 而非 gRPC 调用 Teacher Portal**：Teacher Portal 是独立服务，可能使用不同技术栈，HTTP 是更通用的集成方式。
2. **透传调用方 JWT（替代 X-Admin-Key）**：不再使用静态共享密钥 `TeacherPortal:AdminApiKey`，改为透传调用方自身的 `Authorization: Bearer` 头。Teacher Portal 的 `check-teacher` 改为 `[Authorize]`，接受任意已认证用户。
3. **使用 IHttpClientFactory 创建 HttpClient**：已从 `new HttpClient()` 改为通过 DI 注入 `IHttpClientFactory.CreateClient("TeacherPortal")`，避免 TCP 端口耗尽（TIME_WAIT 积累）和 DNS 刷新失效问题。命名客户端 "TeacherPortal" 在 Program.cs 中注册，配置了 BaseAddress 和 3 秒超时。
4. **`teacher-portal-config` 固定返回空 `url`（同域相对路径方案）**：生产部署中 user_portal 与 teacher_portal 共用同一域名（如 `https://ry.zhoufan.asia`），通过路径前缀区分（teacher_portal 在 `/teacher/` 下）。前端基于当前 host 用相对路径 `/teacher${ssoPath}` 构造表单 POST，浏览器解析为 `${当前origin}/teacher${ssoPath}`。
   - 由于 user_portal 与 teacher_portal **同域同源**，localStorage **同源共享**（localStorage 按 origin 隔离，不按路径隔离），SSO 响应 HTML 写入的 `teacherAuthToken` 可被 teacher_portal 前端读取。
   - **换域名部署无需改任何配置**：相对路径基于当前 host 自动适配。
   - `TeacherPortal:Url`（内部 docker URL，如 `http://ruoyu-teacher-portal-api:5004`）仅用于后端服务间 HTTP 调用（如 `CheckTeacher`），不返回给前端。
5. **本地开发使用 vite 代理**：`vite.config.ts` 中 `/teacher` → `http://localhost:5004`，前端构造的相对路径 `/teacher/api/auth/sso` 在开发环境下通过 vite 代理打到 teacher_portal 后端。开发环境 user_portal (:5173) 与 teacher_portal (:5174) 不同源，但 vite 代理让请求表现为同源。
