# 图片查看 — 设计说明 (DESIGN)

> **Portal 特有逻辑**：本模块（`GET /api/image` 图片代理，302 重定向到预签名 URL）为 user_portal 本地 ImageController，不属于共享库。共享库 `Ruoyu.Study.MistakeUploadBff.Shared` 不提供图片代理端点（详见 [common BFF 共享库文档 — MistakeUploadBff](../../../../../services/ruoyu.common/docs/bff-shared/MistakeUploadBff.md) 注释），各 Portal 本地实现图片代理，待后续收敛。

## 本功能在项目中的目录与文件结构

```
backend/
├── Controllers/
│   └── ImageController.cs         # GET /api/image — 302 重定向到预签名 URL
└── Program.cs                     # StudentLearningGrpcServiceClient 注册, MistakeGrpcServiceClient 注册
```

## 关键接口签名和数据结构定义

```csharp
// ImageController.cs
[HttpGet] [AllowAnonymous]
Task<IActionResult> GetImage(CancellationToken ct);

// gRPC 请求/响应
// Student: GetPresignedUrlRequest { ObjectPath, ExpirySeconds, Size }
// Mistake: GetPresignedUrlRequest { ObjectPath, ExpirySeconds }
// 共同响应: PresignedUrlResponse { Url }
```

## 依赖的数据库表/字段/索引

无。本服务不拥有数据库。

## 数据流/调用链

```
GET /api/image?path={path}&size={size}
  → ImageController.GetImage()
    → 路径安全校验（禁止 .., 绝对路径, 空路径）
    → if path.StartsWith("mistakes/"):
        → MistakeGrpcServiceClient.GetPresignedUrlAsync(path, 3600)
    → else:
        → StudentLearningGrpcServiceClient.GetPresignedUrlAsync(path, 3600, size)
    → return Redirect(presignedUrl)  // 302
```

## 关键设计决策和取舍理由

1. **302 重定向而非代理下载**：BFF 不持有 OSS 凭证，不代理图片流量，减少带宽消耗和延迟。客户端直接从 OSS/CDN 下载。
2. **路径前缀路由**：`mistakes/` 前缀路由到 Mistake Service，其他路由到 Student Service。路径前缀是命名空间的自然分界。
3. **AllowAnonymous**：图片查看不需要认证，因为图片 URL 可能被直接引用。预签名 URL 本身有时效性保护。
4. **size 参数仅传给 Student Service**：Mistake Service 的 GetPresignedUrl 不支持 size 参数，缩略图仅对 uploads/ 路径有意义。
5. **预签名 URL 有效期 3600s**：1 小时足够前端完成图片加载，同时不会暴露过长时间的访问权限。
