# 图片查看与缩略图 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
现有测试文件：test/WebApi.Tests/ImageControllerTests.cs（与 ImageUpload 共享）
测试基类：TestBase

## 单元测试 — Given-When-Then 格式

### UT-01 GetImage_WithValidPath_ReturnsImage

- **Given** OSS 对象存在，返回有效 JPEG 数据（20 字节，以 FF D8 FF E0 开头）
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

## 遗漏的测试场景

- size=small/thumbnail/medium 的缩略图生成场景
- 缓存命中场景
- 图片宽度小于目标尺寸时不放大的场景
- OSS 返回空流的场景
- OSS 返回数据 <16 字节的场景
- Content-Type 根据 .png/.gif/.webp 扩展名变化的场景
- Cache-Control 头验证
- X-Content-Type-Options: nosniff 验证
- ThumbnailService 单元测试（当前无独立测试文件）
