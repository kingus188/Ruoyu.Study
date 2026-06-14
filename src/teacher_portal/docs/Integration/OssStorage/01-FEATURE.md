# OSS 存储集成 (OssStorage)

## 核心用户故事

> 作为 Teacher Portal，我需要通过 gRPC 代理获取图片预签名 URL，实现图片查看功能。

## 集成点清单

| 接口 | 方向 | 类型 | 用途 |
|------|------|------|------|
| StudentLearningGrpcService.GetPresignedUrl | 出 | gRPC | 获取非 mistakes/ 路径图片预签名 URL |
| MistakeGrpcService.GetPresignedUrl | 出 | gRPC | 获取 mistakes/ 路径图片预签名 URL |

## 失败语义

| 场景 | 失败处理 |
|------|----------|
| gRPC 调用失败 | 返回 502 Bad Gateway |

## 说明

- Teacher Portal 不直接访问 OSS，不持有 OSS 凭证
- 所有 OSS 操作通过 gRPC 代理到 Student/Mistake 服务完成
- 图片查看接口返回 302 重定向到预签名 URL，由 OSS/CDN 直接提供图片服务
- 缩略图由后端服务在 GetPresignedUrl 中通过 size 参数处理
