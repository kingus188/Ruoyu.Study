# 图片代理 — 约定与规范 (CONVENTIONS)

## 命名约定

- 路由：/api/image
- 查询参数：path, size
- size 值：small, thumbnail/thumb/t, medium/m, full（默认）

## 日志和安全要求

- gRPC 调用失败记录 Warning 日志
- 路径安全检查阻止目录遍历攻击
- BFF 不持有 OSS 凭证，通过 gRPC 获取预签名 URL

## 错误消息格式约定

| 场景 | 处理方式 |
|------|----------|
| 缺少 path | 400 { message: "缺少图片路径" } |
| 非法路径 | 400 { message: "非法路径" } |
| gRPC 调用失败 | 502 Bad Gateway |
