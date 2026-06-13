# OSS 存储集成 (OssStorage)

## 核心用户故事

> 作为 Teacher Portal，我需要从 OSS 读取图片并按需生成缩略图。

## 集成点清单

| 接口 | 方向 | 类型 | 用途 |
|------|------|------|------|
| IOssService.ObjectExistsAsync | 出 | HTTP | 检查图片是否存在 |
| IOssService.DownloadAsync | 出 | HTTP | 下载图片 |
| IOssService.UploadAsync | 出 | HTTP | 上传图片（当前未使用） |

## 失败语义

| 场景 | 失败处理 |
|------|----------|
| 图片不存在 | 返回 404 Not Found |
| OSS 不可用 | 返回 404 Not Found |

## 配置

| 配置项 | 说明 |
|--------|------|
| Oss:Endpoint | OSS 端点（默认 localhost:8333） |
| Oss:AccessKey | 访问密钥 |
| Oss:SecretKey | 密钥 |
| Oss:BucketName | 桶名（默认 ruoyu-study） |

## 说明

- IOssService 由 Ruoyu.Study.Common 包提供
- 当前仅使用读取功能（ObjectExists + Download）
- 缩略图由本地 ThumbnailService 生成，不依赖 OSS 处理
