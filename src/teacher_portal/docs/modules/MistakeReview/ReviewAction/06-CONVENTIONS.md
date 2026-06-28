# 审核操作 — 约定与规范 (CONVENTIONS)

## 命名约定

- 路由：/api/mistake/review-item
- reviewStatus：2=确认, 3=退回

## 日志和安全要求

- 审核失败记录 LogWarning
- 跨服务清理失败记录 LogWarning

## 错误消息格式约定

| 场景 | 消息文本 |
|------|----------|
| 缺少错题ID | "缺少错题ID" |
| 审核状态无效 | "审核结果只能是确认(2)或退回(3)" |
| 退回原因为空 | "退回原因不能为空" |
| gRPC 调用失败 | 502 Bad Gateway |
