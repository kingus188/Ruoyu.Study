# 待审核列表 — 约定与规范 (CONVENTIONS)

## 命名约定

- 路由：/api/mistake/pending-reviews, /api/mistake/pending-items
- 查询参数：page, pageSize, subjects（逗号分隔）

## 日志和安全要求

- gRPC 调用失败记录 LogError
- 单个上传记录查询失败记录 LogWarning（不阻塞整体）

## 错误消息格式约定

| 场景 | 处理方式 |
|------|----------|
| Mistake Service 不可用 | 502 Bad Gateway |
| 单个上传查询失败 | 跳过该上传，继续处理 |
