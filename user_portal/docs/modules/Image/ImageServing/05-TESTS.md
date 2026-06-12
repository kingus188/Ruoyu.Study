# 图片查看与缩略图 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
测试文件：
- `test/WebApi.Tests/ImageControllerTests.cs`（与 ImageUpload 共享）
- `test/WebApi.Tests/ThumbnailServiceTests.cs`（独立服务测试）
测试基类：TestBase（ImageController）/ 直接实例化（ThumbnailService）

## ImageController 单元测试

### UT-01 GetImage_WithValidPath_ReturnsImage
- **Given** OSS 对象存在，返回有效 JPEG 数据
- **When** 调用 GET /api/image?path=test/image.jpg
- **Then** 返回 200，内容非空

### UT-02 GetImage_WithInvalidPath_ReturnsBadRequest
- **Given** path 包含 ".."
- **When** 调用 GET /api/image?path=../invalid/path.jpg
- **Then** 返回 400

### UT-03 GetImage_WithNonExistentPath_ReturnsNotFound
- **Given** OSS 对象不存在
- **When** 调用 GET /api/image?path=nonexistent/image.jpg
- **Then** 返回 404

### UT-04 GetImage_WithSizeSmall_ReturnsThumbnail
- **Given** OSS 对象存在，size=small
- **When** 调用 GET /api/image?path=test/image.jpg&size=small
- **Then** 返回 200

### UT-05 GetImage_WithMissingPath_ReturnsBadRequest
- **Given** path 参数缺失
- **When** 调用 GET /api/image
- **Then** 返回 400

### UT-06 GetImage_WithPathStartingWithSlash_ReturnsBadRequest
- **Given** path 以 / 开头（路径遍历防护）
- **When** 调用 GET /api/image?path=/etc/passwd
- **Then** 返回 400

## ThumbnailService 单元测试

### UT-07 GenerateThumbnail_FullSize_ReturnsOriginalData
- **Given** ImageSize.Full
- **When** 调用 GenerateThumbnailAsync
- **Then** 返回原始数据，不缩放

### UT-08 GenerateThumbnail_SmallSize_ResizesImage
- **Given** 800x600 图片，ImageSize.Small
- **When** 调用 GenerateThumbnailAsync
- **Then** 返回缩放后的 JPEG 数据

### UT-09 GenerateThumbnail_ImageSmallerThanTarget_ReturnsOriginal
- **Given** 50x50 图片，ImageSize.Small（目标 100px）
- **When** 调用 GenerateThumbnailAsync
- **Then** 返回原始数据，不放大

### UT-10 GenerateThumbnail_CachesResult
- **Given** 同一 objectPath + size
- **When** 连续调用两次
- **Then** 第二次命中缓存

### UT-11 GenerateThumbnail_PngExtension_ReturnsPngContentType
- **Given** .png 扩展名，ImageSize.Full
- **When** 调用 GenerateThumbnailAsync
- **Then** ContentType 为 image/png

### UT-12 GenerateThumbnail_GifExtension_ReturnsGifContentType
- **Given** .gif 扩展名，ImageSize.Full
- **When** 调用 GenerateThumbnailAsync
- **Then** ContentType 为 image/gif

### UT-13 GenerateThumbnail_WebpExtension_ReturnsWebpContentType
- **Given** .webp 扩展名，ImageSize.Full
- **When** 调用 GenerateThumbnailAsync
- **Then** ContentType 为 image/webp

### UT-14 GenerateThumbnail_MediumSize_ResizesTo800
- **Given** 1600x1200 图片，ImageSize.Medium
- **When** 调用 GenerateThumbnailAsync
- **Then** 返回缩放后的 JPEG 数据

### UT-15 GenerateThumbnail_DifferentSizes_ProduceDifferentCacheKeys
- **Given** 同一图片，不同 size
- **When** 分别生成 Small 和 Thumbnail
- **Then** 产生不同的缓存结果

## Mock 配置要点

- ThumbnailService 测试直接实例化，使用真实的 MemoryCache
- ImageController 测试通过 CustomWebApplicationFactory 注入 MockOssService
- 缩略图测试使用 SixLabors.ImageSharp 生成有效 JPEG 数据

## 遗漏的测试场景

- OSS 返回空流的场景
- OSS 返回数据 <16 字节的场景
- Cache-Control 头验证
- X-Content-Type-Options: nosniff 验证
