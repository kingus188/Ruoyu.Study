# 图片查看 — 约定与规范 (CONVENTIONS)

## 命名约定

| 类别 | 约定 | 示例 |
|------|------|------|
| 路径前缀路由 | `mistakes/` → Mistake gRPC，其他 → Student gRPC | mistakes/2024/01/abc.jpg |
| size 参数值 | full/medium/small/thumbnail | size=small |
| 预签名 URL 有效期 | 3600 秒（1 小时） | ExpirySeconds=3600 |

## 日志和安全要求

| 场景 | 日志级别 | 日志消息格式 |
|------|----------|-------------|
| 图片请求进入 | Information | `>>> /api/image 请求进入, Path: {Path}, RawQs: {RawQs}` |
| gRPC GetPresignedUrl 成功 | Debug | `GetPresignedUrl 成功, Path: {Path}, Service: {Service}` |
| gRPC 调用失败 | Error | `GetPresignedUrl 失败, Path: {Path}, StatusCode: {StatusCode}` |
| 路径安全校验失败 | Warning | `非法路径请求, Path: {Path}` |

## 错误消息格式约定

| 场景 | HTTP 状态码 | 消息文本 |
|------|------------|---------|
| 缺少图片路径 | 400 | "缺少图片路径" |
| 非法路径 | 400 | "非法路径" |
| gRPC 服务不可用 | 502 | "图片服务暂不可用" |
