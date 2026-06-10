# 身份用户管理 — 约定与规范 (CONVENTIONS)

## 命名约定

- Identity HTTP 接口使用 X-Admin-AppId 和 X-Admin-AppSecret 请求头认证

## 错误消息格式约定

| 场景 | 消息文本 |
|------|----------|
| Identity 未配置 | "Identity service not configured" |
| Identity 不可用 | "Identity service unavailable" |
| 用户已是教师 | "User is already a teacher" |
| 用户不是教师 | "User is not a teacher" |
