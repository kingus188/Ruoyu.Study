# 短信登录 — 约定与规范 (CONVENTIONS)

## 命名约定

| 类别 | 约定 | 示例 |
|------|------|------|
| Controller | {Domain}Controller | AuthController |
| 请求模型 | {Action}Request | SmsLoginRequest, SmsSendCodeRequest |
| 响应模型 | {Action}Response | LoginResponse |
| API 路由 | api/{domain}/{action} | api/auth/sms-login |
| gRPC 客户端字段 | _{service}Client | _studentClient |
| HttpClient 字段 | _httpClientFactory.CreateClient("{Service}") | _httpClientFactory.CreateClient("IdentityService") |
| 下游 HTTP 集成 DTO | Identity{Action}Request/Response | IdentityTokenRequest, IdentityTokenResponse |

## 日志和安全要求

| 场景 | 日志级别 | 日志消息格式 |
|------|----------|-------------|
| 发送短信验证码请求 | Information | `发送短信验证码请求, Phone: {Phone}` |
| Student Service 查询失败 | Warning | `学生服务查询失败, UserId: {UserId}` |
| Identity Service 调用失败 | Error | `身份服务调用失败, Phone: {Phone}` |

## 错误消息格式约定

| 场景 | HTTP 状态码 | 消息文本 |
|------|------------|---------|
| 手机号格式不正确 | 400 | "手机号格式不正确" |
| 手机号和验证码不能为空 | 400 | "手机号和验证码不能为空" |
| Identity Service 不可用 | 502 | (无消息体) |
