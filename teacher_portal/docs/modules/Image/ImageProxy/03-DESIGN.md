# 图片代理 — 设计说明 (DESIGN)

## 文件结构

```
backend/Controllers/ImageController.cs   # GetImage
backend/Services/ThumbnailService.cs     # GenerateThumbnailAsync
```

## 关键接口签名

```csharp
// ImageController
[HttpGet]
[AllowAnonymous]
Task<IActionResult> GetImage(CancellationToken cancellationToken)

// ThumbnailService
Task<(byte[] Data, string ContentType)> GenerateThumbnailAsync(Stream sourceStream, string objectPath, ImageSize size)

enum ImageSize { Small, Thumbnail, Medium, Full }
```

## 尺寸映射

| ImageSize | 目标宽度 | JPEG 质量 |
|-----------|----------|-----------|
| Small | 100px | 70 |
| Thumbnail | 200px | 75 |
| Medium | 800px | 85 |
| Full | 原图 | - |

## 数据流

```
GET /api/image?path=xxx&size=small
  ├─ 路径安全检查
  ├─ IOssService.ObjectExistsAsync
  ├─ IOssService.DownloadAsync
  ├─ [if size != Full] ThumbnailService.GenerateThumbnailAsync
  │   ├─ MemoryCache 查找
  │   ├─ ImageSharp 加载 + 缩放
  │   └─ MemoryCache 存储
  └─ 返回 FileResult
```

## 依赖的外部服务

- IOssService（Ruoyu.Study.Common）：S3 或本地文件系统
