# 图片查看与缩略图 — 约定与规范 (CONVENTIONS)

## 命名约定

| 类别 | 约定 | 示例 |
|------|------|------|
| 缩略图缓存 key | thumb:{objectPath}:{size} | thumb:uploads/2024/01/01/abc/upload.jpg:Small |
| size 参数值 | full/medium/small/thumbnail(t/thumb/m) | size=small |
| ImageSize 枚举 | Small/Thumbnail/Medium/Full | ImageSize.Small |

## 日志和安全要求

| 场景 | 日志级别 | 日志消息格式 |
|------|----------|-------------|
| 图片请求进入 | Information | `>>> /api/image 请求进入, Path: {Path}, RawQs: {RawQs}` |
| OSS 对象不存在 | Warning | `OSS 对象不存在, Path: {Path}` |
| OSS 下载完成 | Information | `OSS 下载完成, Path: {Path}, StreamLength: {StreamLength}` |
| OSS 返回空流 | Warning | `OSS 返回空流但对象存在, Path: {Path}` |
| OSS 数据过小 | Warning | `OSS 返回数据过小, Path: {Path}, Length: {Length}, Hex: {Hex}` |
| 图片加载失败 | Warning | `图片加载失败, Path: {Path}, Size: {Size}` |
| 缩略图生成 | Information | `Generated thumbnail: {Path} → {Size} ({Width}x{Height})` |
| 缩略图缓冲 | Information | `ThumbnailService 缓冲完成, Path: {Path}, DataSize: {DataSize}` |

## 错误消息格式约定

| 场景 | HTTP 状态码 | 消息文本 |
|------|------------|---------|
| 缺少图片路径 | 400 | "缺少图片路径" |
| 非法路径 | 400 | "非法路径" |
| 图片不存在 | 404 | (无消息体) |
