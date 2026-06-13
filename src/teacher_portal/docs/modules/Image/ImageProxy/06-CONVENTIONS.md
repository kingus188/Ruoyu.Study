# 图片代理 — 约定与规范 (CONVENTIONS)

## 命名约定

- 路由：/api/image
- 查询参数：path, size
- size 值：small, thumbnail/thumb/t, medium/m, full（默认）

## 日志和安全要求

- 图片加载失败记录 Warning 日志
- 路径安全检查阻止目录遍历攻击
- 响应头 X-Content-Type-Options: nosniff

## 错误消息格式约定

| 场景 | 处理方式 |
|------|----------|
| 缺少 path | 400 { message: "缺少图片路径" } |
| 非法路径 | 400 { message: "非法路径" } |
| 图片不存在 | 404 Not Found |
| 加载失败 | 404 Not Found |
