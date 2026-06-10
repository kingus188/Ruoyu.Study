# 图片查看与缩略图 — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
backend/
├── Controllers/
│   └── ImageController.cs         # GET /api/image
├── Services/
│   └── ThumbnailService.cs        # 缩略图生成与缓存
└── Program.cs                     # IOssService 注册, ThumbnailService 注册, MemoryCache 注册
```

## 关键接口签名和数据结构定义

```csharp
// ImageController.cs
[HttpGet] [AllowAnonymous]
Task<IActionResult> GetImage(CancellationToken ct);

// ThumbnailService.cs
public enum ImageSize { Small, Thumbnail, Medium, Full }

public class ThumbnailService
{
    Task<(byte[] Data, string ContentType)> GenerateThumbnailAsync(
        Stream sourceStream, string objectPath, ImageSize size);
}

// 尺寸映射
Small = 100px, Thumbnail = 200px, Medium = 800px, Full = 原图
```

## 依赖的数据库表/字段/索引

无。本服务不拥有数据库。

## 数据流/调用链

```
GET /api/image?path={path}&size={size}
  → ImageController.GetImage()
    → 路径安全校验（禁止 .., 绝对路径）
    → IOssService.ObjectExistsAsync(path)
    → IOssService.DownloadAsync(path)
    → 数据有效性检查（空流、<16 字节）
    → if size == Full: 直接返回原图
    → else: ThumbnailService.GenerateThumbnailAsync(stream, path, size)
       → 检查内存缓存 (key: "thumb:{path}:{size}")
       → ImageSharp 加载图片
       → if 宽度 <= 目标: 返回原图
       → else: 缩放 + JPEG 编码
       → 写入缓存
    → 设置 Cache-Control 头
    → 返回 FileResult
```

## 关键设计决策和取舍理由

1. **AllowAnonymous**：图片查看不需要认证，因为图片 URL 可能被直接引用。[推断]
2. **16 字节最小检查**：用于检测 OSS 返回的无效数据（正常 JPEG 头至少 16 字节）。
3. **缩略图统一输出 JPEG**：简化处理逻辑，JPEG 压缩率适合照片类图片。
4. **缓存 key 格式**：`thumb:{objectPath}:{size}`，确保路径和尺寸唯一标识缓存。
5. **ImageSharp Lanczos3 重采样**：高质量缩放算法，适合缩小操作。
