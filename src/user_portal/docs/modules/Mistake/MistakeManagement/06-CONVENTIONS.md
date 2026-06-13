# 错题管理 — 约定与规范 (CONVENTIONS)

## 命名约定

| 类别 | 约定 | 示例 |
|------|------|------|
| Controller | {Domain}Controller | MistakeController |
| 响应模型 | {Action}Response | MistakeListResponse, MistakeDetailResponse |
| 列表项模型 | {Domain}Item | MistakeItem, MistakeDetailItem |
| API 路由 | api/{domain}/{action} | api/mistake/list |

## 日志和安全要求

| 场景 | 日志级别 | 日志消息格式 |
|------|----------|-------------|
| 错题列表查询失败 | Error | `错题列表查询失败, StudentId: {StudentId}` |
| 错题详情查询失败 | Error | `错题详情查询失败, Id: {Id}` |
| 错题删除服务调用失败 | Error | `错题删除服务调用失败, Id: {Id}` |

## 错误消息格式约定

| 场景 | HTTP 状态码 | 消息文本 |
|------|------------|---------|
| 缺少学生ID | 400 | "缺少学生ID" |
| 错题不存在或无权操作 | 200 | "错题不存在或无权操作" |
| 已确认错题不可删除 | 200 | "该错题已确认，无法删除" |
| 删除成功 | 200 | "删除成功" |
| 下游服务不可用 | 502 | (无消息体) |
