# 审核操作 — 约定与规范 (CONVENTIONS)

## 命名约定

- 路由：/api/mistake/review-item, /api/mistake/batch-review
- reviewStatus：2=确认, 3=驳回

## 日志和安全要求

- 审核失败记录 LogWarning（单条）或 LogError（整体 gRPC 失败）
- 跨服务清理失败记录 LogWarning

## 错误消息格式约定

| 场景 | 消息文本 |
|------|----------|
| 缺少错题ID | "缺少错题ID" |
| 审核状态无效 | "审核结果只能是确认(2)或驳回(3)" |
| 未选择错题 | "未选择任何错题" |
| 批量部分失败 | "审核完成，{n} 条成功，{m} 条失败" |
| gRPC 整体失败 | 502 Bad Gateway |
