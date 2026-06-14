# 图片代理 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
测试文件：TeacherWebApi.Tests/ImageControllerTests.cs
测试基类：TestBase

## 单元测试 — Given-When-Then 格式

### UT-01 GetImage_WithValidUploadsPath_ReturnsRedirect

- **Given** path="uploads/test/image.jpg"，Mock StudentLearningGrpcServiceClient.GetPresignedUrlAsync 返回 URL
- **When** 调用 GET /api/image?path=uploads/test/image.jpg
- **Then** 返回 302，Location 头指向预签名 URL

### UT-02 GetImage_WithMistakesPath_CallsMistakeGrpc

- **Given** path="mistakes/test/image.jpg"，Mock MistakeGrpcServiceClient.GetPresignedUrlAsync 返回 URL
- **When** 调用 GET /api/image?path=mistakes/test/image.jpg
- **Then** 返回 302，调用 Mistake gRPC 而非 Student gRPC

### UT-03 GetImage_WithInvalidPath_ReturnsBadRequest

- **Given** path 包含 ".."
- **When** 调用 GET /api/image?path=../invalid/path.jpg
- **Then** 返回 400

### UT-04 GetImage_WithMissingPath_ReturnsBadRequest

- **Given** path 参数缺失
- **When** 调用 GET /api/image
- **Then** 返回 400

### UT-05 GetImage_WithPathStartingWithSlash_ReturnsBadRequest

- **Given** path 以 / 开头
- **When** 调用 GET /api/image?path=/etc/passwd
- **Then** 返回 400

### UT-06 GetImage_WithGrpcFailure_ReturnsBadGateway

- **Given** gRPC 调用抛出 RpcException
- **When** 调用 GET /api/image?path=uploads/test/image.jpg
- **Then** 返回 502

### UT-07 GetImage_WithSizeParameter_PassesSizeToGrpc

- **Given** path="uploads/test/image.jpg"，size=small
- **When** 调用 GET /api/image?path=uploads/test/image.jpg&size=small
- **Then** Student gRPC GetPresignedUrlAsync 被调用时 size="small"

## Mock 配置要点

- ImageController 测试通过 CustomWebApplicationFactory 注入 Mock StudentLearningGrpcServiceClient 和 Mock MistakeGrpcServiceClient
- 不再需要 MockOssService 或 ThumbnailService

## 遗漏的测试场景

- 预签名 URL 为空时的处理
- Mistake gRPC 调用失败的 502 场景
