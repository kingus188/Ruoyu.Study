# OSS 存储集成 (OssStorage)

## 核心用户故事

> 作为 Teacher Portal，我需要通过 gRPC 代理获取图片预签名 URL，实现图片查看功能。

## 集成点清单

| 接口 | 方向 | 类型 | 用途 |
|------|------|------|------|
| StudentLearningGrpcService.GetPresignedUrl | 出 | gRPC | 获取非 mistakes/ 路径图片预签名 URL |
| MistakeGrpcService.GetPresignedUrl | 出 | gRPC | 获取 mistakes/ 路径图片预签名 URL |
| Student HTTP Stage/Promote Review Image | 出 | HTTP | 暂存并转正教师批改渲染图 |

## 失败语义

| 场景 | 失败处理 |
|------|----------|
| gRPC 调用失败 | 返回 502 Bad Gateway |

## 说明

- Teacher Portal 不直接访问 OSS，不持有 OSS 凭证
- 所有 OSS 操作通过 gRPC 代理到 Student/Mistake 服务完成
- 图片查看接口返回 302 重定向到预签名 URL；生产地址使用平台公共
  `https://ry.zhoufan.asia/oss/`，由 User Web Nginx 统一代理
- Teacher Portal 的 Nginx 不维护 `/oss/` location，也不需要配置 SeaweedFS 上游地址
- 缩略图由后端服务在 GetPresignedUrl 中通过 size 参数处理
- 批注编辑器读取原图时由 Teacher BFF 校验作业归属并同源返回图片字节，避免预签名重定向导致浏览器 Canvas 被跨域污染。
- 批改渲染图只能转正到 `uploads/homework/{homeworkId}/{studentId}/reviews/{revisionId}.jpg`；Homework 元数据写入失败时 BFF 调用受限删除接口补偿。
