# 短信登录 — 约定与规范 (CONVENTIONS)

## 命名约定

- API 路由：kebab-case（如 send-sms-code, sms-login）
- 请求模型：PascalCase（如 SmsSendCodeRequest, SmsLoginRequest）
- 响应字段：camelCase（JSON 序列化默认）

## 日志和安全要求

- 手机号记录到日志时使用完整号码（当前实现，建议脱敏处理）
- 验证码不记录到日志
- Token 不记录到日志

## 错误消息格式约定

| 场景 | 消息文本 |
|------|----------|
| 手机号格式不正确 | "手机号格式不正确" |
| 手机号和验证码为空 | "手机号和验证码不能为空" |
| 非教师手机号 | "该账号暂无教师权限，请联系管理员开通" |
| 角色验证失败 | "教师权限验证失败，请确认回调服务已正确配置" |
| Identity 服务不可用 | 返回 502 Bad Gateway（无消息体） |
