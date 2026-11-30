# 教师身份检查 — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
backend/
├── Controllers/
│   └── AuthController.cs          # check-teacher
└── Program.cs                     # TeacherPortal 配置节注册
```

## 关键接口签名和数据结构定义

```csharp
// AuthController.cs
[HttpGet("check-teacher")]
Task<IActionResult> CheckTeacher();

// 配置节（AdminApiKey 已移除，改为透传调用方 JWT）
"TeacherPortal": {
    "Url": "http://localhost:5004"     // 内部 URL：用于 user_portal 后端 → teacher_portal 后端的服务间 HTTP 调用（CheckTeacher）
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
```

## 关键设计决策和取舍理由

1. **使用 HTTP 而非 gRPC 调用 Teacher Portal**：Teacher Portal 是独立服务，可能使用不同技术栈，HTTP 是更通用的集成方式。
2. **透传调用方 JWT（替代 X-Admin-Key）**：不再使用静态共享密钥 `TeacherPortal:AdminApiKey`，改为透传调用方自身的 `Authorization: Bearer` 头。Teacher Portal 的 `check-teacher` 改为 `[Authorize]`，接受任意已认证用户。
3. **使用 IHttpClientFactory 创建 HttpClient**：已从 `new HttpClient()` 改为通过 DI 注入 `IHttpClientFactory.CreateClient("TeacherPortal")`，避免 TCP 端口耗尽（TIME_WAIT 积累）和 DNS 刷新失效问题。命名客户端 "TeacherPortal" 在 Program.cs 中注册，配置了 BaseAddress 和 3 秒超时。
4. **跳转 Teacher Portal**：由共享 `portalSwitch.ts` 完成，见[同域连续切换契约](../../../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md#同域连续切换契约)；原 `teacher-portal-config` 接口已移除。`TeacherPortal:Url`（内部 docker URL）仅用于后端服务间 HTTP 调用（`CheckTeacher`），不返回给前端。
5. **本地开发使用 vite 代理**：`vite.config.ts` 中 `/teacher` → `http://localhost:5004`，前端构造的相对路径 `/teacher/api/auth/sso` 在开发环境下通过 vite 代理打到 teacher_portal 后端。开发环境 user_portal (:5173) 与 teacher_portal (:5174) 不同源，但 vite 代理让请求表现为同源。
