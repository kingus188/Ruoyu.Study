# 教师身份检查 — 约定与规范 (CONVENTIONS)

## 命名约定

| 类别 | 约定 | 示例 |
|------|------|------|
| 配置节 | TeacherPortal:{Key} | TeacherPortal:InternalUrl |
| HTTP 头 | X-Admin-Key | 内部服务间认证 |
| HttpClient | IHttpClientFactory.CreateClient("TeacherPortal") | 避免端口耗尽，Program.cs 注册 |

## 日志和安全要求

| 场景 | 日志级别 | 日志消息格式 |
|------|----------|-------------|
| Teacher Portal 请求失败 | Warning | `Check-teacher request failed` |

## 错误消息格式约定

| 场景 | HTTP 状态码 | 消息文本 |
|------|------------|---------|
| Teacher Portal 不可用 | 200 | isTeacher=false（降级） |
| AdminApiKey 未配置 | 200 | isTeacher=false（降级） |
