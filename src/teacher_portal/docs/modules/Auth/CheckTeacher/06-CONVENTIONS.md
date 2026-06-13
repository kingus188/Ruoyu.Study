# 教师身份检查 — 约定与规范 (CONVENTIONS)

## 命名约定

- 路由：/api/auth/check-teacher
- 查询参数：userId, phone

## 日志和安全要求

- 管理员认证失败不记录日志（避免日志注入）

## 错误消息格式约定

| 场景 | 处理方式 |
|------|----------|
| Admin:ApiKey 未配置 | 503 Service Unavailable |
| X-Admin-Key 不匹配 | 401 Unauthorized |
