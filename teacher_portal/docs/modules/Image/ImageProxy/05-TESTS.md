# 图片代理 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
测试文件：TeacherWebApi.Tests/ImageControllerTests.cs
测试基类：TestBase

## 已有测试场景

### UT-01 GetImage_WithMissingPath_ShouldReturnBadRequest
- **Given**：请求中无 path 查询参数
- **When**：调用 GetImage
- **Then**：返回 400

### UT-02 GetImage_WithIllegalPath_ShouldReturnBadRequest
- **Given**：path 包含路径遍历字符（如 ".."）
- **When**：调用 GetImage
- **Then**：返回 400

### UT-03 GetImage_WithNonExistentObject_ShouldReturnNotFound
- **Given**：OSS 中不存在该对象
- **When**：调用 GetImage
- **Then**：返回 404

### UT-04 GetImage_WithFullSize_ShouldReturnFileStream
- **Given**：合法 path，OSS 对象存在，无 size 参数
- **When**：调用 GetImage
- **Then**：返回 FileStreamResult，ContentType 为 image/jpeg

### UT-05 GetImage_WithThumbnailSize_ShouldReturnThumbnail
- **Given**：合法 path，OSS 对象存在，size=small
- **When**：调用 GetImage
- **Then**：返回 FileContentResult，包含缩略图数据
