# 图片上传 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
现有测试文件：test/WebApi.Tests/ImageControllerTests.cs
测试基类：TestBase

## 单元测试 — Given-When-Then 格式

### UT-01 UploadPart_WithValidFile_ReturnsSuccess

- **Given** 请求包含有效图片文件，Mock OssService 返回上传路径
- **When** 调用 POST /api/image/upload-part
- **Then** 返回 200，partId 非空

### UT-02 Upload_WithValidData_ReturnsSuccess

- **Given** studentId="student-1"，partIds=["part1","part2"]，Mock StudentLearning 返回成功
- **When** 调用 POST /api/image/upload
- **Then** 返回 200，Success=true，UploadRecordId="record-1"，ImageCount=2

### UT-03 Upload_WithoutStudentId_ReturnsBadRequest

- **Given** studentId 为空
- **When** 调用 POST /api/image/upload
- **Then** 返回 400

### UT-04 CheckImages_WithValidData_ReturnsResults

- **Given** studentId 和 imageHashes 非空，Mock 返回 2 条结果
- **When** 调用 POST /api/image/check-images
- **Then** 返回 200，Results 有 2 条，第一条 Exists=true，第二条 Exists=false

### UT-05 GetImage_WithValidPath_ReturnsImage

- **Given** OSS 对象存在且数据有效（≥16 字节，JPEG 头）
- **When** 调用 GET /api/image?path=test/image.jpg
- **Then** 返回 200，内容为图片数据

### UT-06 GetImage_WithInvalidPath_ReturnsBadRequest

- **Given** path 包含 ".."
- **When** 调用 GET /api/image?path=../invalid/path.jpg
- **Then** 返回 400

### UT-07 GetImage_WithNonExistentPath_ReturnsNotFound

- **Given** OSS 对象不存在
- **When** 调用 GET /api/image?path=nonexistent/image.jpg
- **Then** 返回 404

## 遗漏的测试场景

- 文件为空或超过 15MB 的 upload-part 场景
- OSS 上传失败的 upload-part 场景
- partId 包含非法字符的 upload 场景
- Student Service gRPC 调用失败的 upload 场景
- Student Service gRPC 调用失败的 check-images 场景
- 缺少 imageHashes 的 check-images 场景
- OSS 返回空流或数据过小（<16 字节）的 GetImage 场景
- 缩略图生成的 GetImage 场景（size=small/thumbnail/medium）
