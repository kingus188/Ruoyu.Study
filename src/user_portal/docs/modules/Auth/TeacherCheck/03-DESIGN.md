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

// 配置节
"TeacherPortal": {
    "Url": "http://localhost:5004",        // 后端→teacher portal 内部调用地址（check-teacher）
    "PublicUrl": "https://ry.zhoufan.asia/teacher", // teacher portal 公共访问 URL（含子路径前缀，前端 SSO 导航用）
    "SsoPath": "/api/auth/sso"
}
```

> `Url` 用于后端发起 check-teacher HTTP 调用（Docker 内网可达）；`PublicUrl` 返回给前端作为 SSO 表单 POST 目标（浏览器可达的公共域名）。两者职责分离。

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
```

## 关键设计决策和取舍理由

1. **使用 HTTP 而非 gRPC 调用 Teacher Portal**：Teacher Portal 是独立服务，可能使用不同技术栈，HTTP 是更通用的集成方式。
2. **透传调用方 JWT（替代 X-Admin-Key）**：不再使用静态共享密钥 `TeacherPortal:AdminApiKey`，改为透传调用方自身的 `Authorization: Bearer` 头。Teacher Portal 的 `check-teacher` 改为 `[Authorize]`，接受任意已认证用户。
3. **使用 IHttpClientFactory 创建 HttpClient**：已从 `new HttpClient()` 改为通过 DI 注入 `IHttpClientFactory.CreateClient("TeacherPortal")`，避免 TCP 端口耗尽（TIME_WAIT 积累）和 DNS 刷新失效问题。命名客户端 "TeacherPortal" 在 Program.cs 中注册，配置了 BaseAddress 和 3 秒超时。
4. **SSO 导航使用公共绝对 URL**：前端 `navigateToTeacherPortal` 通过 `/api/auth/teacher-portal-config` 拉取 `PublicUrl`。若 `PublicUrl` 非空，前端直接 POST 表单到 `${PublicUrl}${ssoPath}`（浏览器可达的公共域名）；若为空则回退到相对路径 `/teacher${ssoPath}`（仅开发环境 Vite proxy 可用）。生产环境必须配置 `TeacherPortal:PublicUrl`，否则 user portal nginx 无 `/teacher/` 反代规则，SSO 请求无法到达 teacher portal 后端。
5. **Url 与 PublicUrl 职责分离**：`Url` 是 Docker 内网地址，仅后端 check-teacher 调用使用；`PublicUrl` 是公共域名，仅返回给前端用于 SSO 导航。两者分开配置避免前端拿到内网不可达地址。
