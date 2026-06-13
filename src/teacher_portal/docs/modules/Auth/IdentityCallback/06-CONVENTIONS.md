# 身份回调 — 约定与规范 (CONVENTIONS)

## 命名约定

- 回调路由：/api/auth/callback
- 请求字段：snake_case（user_id），与 Identity Service 约定一致
- 响应字段：snake_case（roles, permissions, custom_claims）

## 日志和安全要求

- 回调请求记录 Information 日志（包含 userId）

## 错误消息格式约定

无错误消息，始终返回 CallbackResponse。
