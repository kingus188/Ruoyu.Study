# 图片上传 — 约定与规范 (CONVENTIONS)

## 命名约定

| 类别 | 约定 | 示例 |
|------|------|------|
| staging 路径 | uploads/staging/{partId}/upload.jpg | uploads/staging/a1b2c3d4/upload.jpg |
| partId | Guid.ToString("N") 格式 | a1b2c3d4e5f67890 |
| OSS Bucket | OssBucket.Uploads | 上传暂存 |

## 日志和安全要求

| 场景 | 日志级别 | 日志消息格式 |
|------|----------|-------------|
| 上传片段保存到 OSS | Debug | `Upload part saved to OSS: {PartId}, Size: {Size}` |
| 上传片段保存失败 | Warning | `上传片段保存到OSS失败, PartId: {PartId}` |
| 图片上传 gRPC 失败 | Error | `图片上传服务调用失败, StudentId: {StudentId}, StatusCode: {StatusCode}` |
| 图片查重 gRPC 失败 | Error | `图片预检服务调用失败, StudentId: {StudentId}` |

## 错误消息格式约定

| 场景 | HTTP 状态码 | 消息文本 |
|------|------------|---------|
| 缺少图片文件 | 400 | "缺少图片文件" |
| 图片超过 15MB | 400 | "单张图片不能超过15MB" |
| 图片数据读取失败 | 400 | "图片数据读取失败" |
| 图片保存失败 | 400 | "图片保存失败，请重试" |
| 缺少学生ID | 400 | "缺少学生ID" |
| 请至少上传一张图片 | 400 | "请至少上传一张图片" |
| 无效的上传片段标识 | 400 | "无效的上传片段标识" |
| 缺少图片哈希 | 400 | "缺少图片哈希" |
| gRPC 服务不可用 | 502 | "图片上传服务暂不可用 ({StatusCode})" |
