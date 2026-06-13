# 设置默认学生 — 约定与规范 (CONVENTIONS)

## 命名约定

| 类别 | 约定 | 示例 |
|------|------|------|
| Controller | {Domain}Controller | StudentController |
| 请求模型 | {Action}Request | SetDefaultStudentRequest |
| API 路由 | api/{domain}/{action} | api/student/set-default |

## 日志和安全要求

| 场景 | 日志级别 | 日志消息格式 |
|------|----------|-------------|
| 设置默认学生失败 | Error | `设置默认学生失败, StudentId: {StudentId}` |

## 错误消息格式约定

| 场景 | HTTP 状态码 | 消息文本 |
|------|------------|---------|
| 缺少学生ID | 400 | "缺少学生ID" |
| 设置成功 | 200 | "设置成功" |
| 下游服务不可用 | 502 | (无消息体) |
