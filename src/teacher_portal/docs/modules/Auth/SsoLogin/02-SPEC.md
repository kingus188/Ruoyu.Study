# 单点登录 — 详细需求规格 (SPEC)

## 功能概述和用户故事

作为教师，我希望从其他已登录的应用通过 SSO 跳转到教师端，以便无需重新输入密码即可访问教师功能。

## 功能要求清单

- [ ] FR-01：验证请求来源是否在允许源列表中
- [ ] FR-02：从表单中获取 refreshToken 参数
- [ ] FR-03：使用 refreshToken 调用 Identity Service 交换 Token
- [ ] FR-04：验证返回的角色是否包含 teacher
- [ ] FR-05：成功时通过 HTML+JS 将 Token 写入 localStorage 并跳转前端首页
- [ ] FR-06：失败时清除 localStorage 并跳转到失败页

## 详细的验收标准

### AC-FR-01：来源验证
- Given 请求 Origin 不在 Sso:AllowedOrigins 列表中
- When 调用 POST /api/auth/sso
- Then 返回 403 Forbidden

### AC-FR-02：缺少 Token
- Given 请求表单中没有 refreshToken
- When 调用 POST /api/auth/sso
- Then 返回 400

### AC-FR-03：成功登录
- Given refreshToken 有效、Identity 返回成功、角色包含 teacher
- When 调用 POST /api/auth/sso
- Then 返回 HTML，包含 localStorage.setItem 和页面跳转

### AC-FR-04：非教师角色
- Given refreshToken 有效但角色不包含 teacher
- When 调用 POST /api/auth/sso
- Then 返回 HTML，清除 localStorage 并跳转到 ?sso=no_permission

### AC-FR-05-06：异常处理
- Given Identity 调用异常
- When 调用 POST /api/auth/sso
- Then 返回 HTML，跳转到 ?sso=error

## 非功能需求

- 前端基础路径通过 Referer 或 Deployment:BasePath 配置解析
- 返回的 HTML 内容类型为 text/html

## 测试策略

- [当前无测试覆盖] SSO 流程目前没有单元测试
