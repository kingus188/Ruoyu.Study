# 单点登录 — 约定与规范 (CONVENTIONS)

## 命名约定

- SSO 路由：/api/auth/sso
- localStorage 键名：teacherAuthToken, teacherRefreshToken, teacherData, refreshToken

## 日志和安全要求

- SSO 请求被拒绝时记录 Warning 日志（包含 Origin）
- 成功登录时记录 Information 日志（包含 UserId）
- Token 交换失败时记录 Warning 日志

## 错误消息格式约定

| 场景 | 处理方式 |
|------|----------|
| 非允许源 | 返回 403 |
| 缺少 refreshToken | 返回 400 "Missing refresh token" |
| Token 交换失败 | HTML 跳转到 ?sso=failed |
| 非教师角色 | HTML 跳转到 ?sso=no_permission |
| 异常 | HTML 跳转到 ?sso=error |
