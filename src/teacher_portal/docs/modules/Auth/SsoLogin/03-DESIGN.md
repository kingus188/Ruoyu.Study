# 单点登录 — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
backend/Controllers/AuthController.cs   # Sso 方法
backend/Models/AuthModels.cs            # Identity HTTP token 响应 DTO
```

## 关键接口签名和数据结构定义

```csharp
[HttpPost("sso")]
[AllowAnonymous]
Task<IActionResult> Sso(CancellationToken cancellationToken)
```

## 依赖的数据库表/字段/索引

无直接数据库依赖。通过 HTTP 调用 Identity Service。

## 数据流/调用链

```
Other App (with refreshToken)
  │
  └─ POST /api/auth/sso (form: refreshToken)
       ├─ 验证 Origin
       ├─ HTTP POST {IdentityService:Authority}/api/auth/token (grant_type=refresh_token)
       ├─ 验证 teacher 角色
       └─ 返回 HTML（JSON.parse + localStorage + redirect）
```

## 关键设计决策和取舍理由

1. **使用 JSON.parse 方式传递 Token**：SSO 跨域场景下通过返回 HTML 页面，由浏览器执行 JS 写入 localStorage。所有动态数据（accessToken、refreshToken、userInfo、redirectUrl）通过 `System.Text.Json.JsonSerializer.Serialize` 编码为 JSON 字符串，再由 `JSON.parse` 解码后写入 localStorage。此方式避免了 Token 值直接嵌入 JS 字符串导致的 XSS 风险（如 Token 含 `'</script>` 等特殊字符可逃逸脚本上下文）。JSON 序列化会自动转义 `</` 为 `<\/`，防止提前闭合 `<script>` 标签。
2. **前端路径解析**：优先从 Referer 头解析，回退到 Deployment:BasePath 配置
3. **Identity HTTP 调用**：通过 `IHttpClientFactory("IdentityService")` 创建 HttpClient，附加 `X-Admin-AppId` / `X-Admin-AppSecret` 请求头，请求体 JSON 包含 `grant_type=refresh_token` + `refresh_token`
