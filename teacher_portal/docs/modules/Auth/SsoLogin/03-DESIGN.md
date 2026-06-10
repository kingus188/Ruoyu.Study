# 单点登录 — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
backend/Controllers/AuthController.cs   # Sso 方法
```

## 关键接口签名和数据结构定义

```csharp
[HttpPost("sso")]
[AllowAnonymous]
Task<IActionResult> Sso(CancellationToken cancellationToken)
```

## 依赖的数据库表/字段/索引

无直接数据库依赖。通过 gRPC 调用 Identity Service。

## 数据流/调用链

```
Other App (with refreshToken)
  │
  └─ POST /api/auth/sso (form: refreshToken)
       ├─ 验证 Origin
       ├─ AuthGrpcService.GetToken(grantType=refresh_token)
       ├─ 验证 teacher 角色
       └─ 返回 HTML（localStorage + redirect）
```

## 关键设计决策和取舍理由

1. **使用 HTML+JS 方式传递 Token**：SSO 跨域场景下通过返回 HTML 页面，由浏览器执行 JS 写入 localStorage，避免跨域限制 [推断]
2. **前端路径解析**：优先从 Referer 头解析，回退到 Deployment:BasePath 配置
