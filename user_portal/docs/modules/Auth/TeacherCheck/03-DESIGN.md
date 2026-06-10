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
    "InternalUrl": "http://localhost:5004",
    "AdminApiKey": "",
    "SsoPath": "/api/auth/sso"
}
```

## 依赖的数据库表/字段/索引

无。本服务不拥有数据库。

## 数据流/调用链

```
GET /api/auth/check-teacher
  → AuthController.CheckTeacher()
    → 从 JWT Claims 提取 userId, phone
    → 检查 AdminApiKey 是否配置
    → HTTP GET {TeacherPortal}/api/auth/check-teacher?userId=...&phone=...
       (Header: X-Admin-Key)
    → 返回 { isTeacher: bool }
```

## 关键设计决策和取舍理由

1. **使用 HTTP 而非 gRPC 调用 Teacher Portal**：Teacher Portal 是独立服务，可能使用不同技术栈，HTTP 是更通用的集成方式。[推断]
2. **AdminApiKey 为空时直接返回 false**：避免在未配置密钥时发起无效请求，这是安全防护。
3. **每次请求创建新 HttpClient**：当前实现使用 `using var httpClient = new HttpClient()`，未使用 IHttpClientFactory。[待确认] 是否需要优化为连接池。
