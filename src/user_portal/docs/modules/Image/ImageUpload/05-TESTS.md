# 图片上传 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
现有测试文件：test/WebApi.Tests/ImageControllerTests.cs
测试基类：TestBase

## 单元测试 — Given-When-Then 格式

### UT-01 UploadPart_WithValidFile_ReturnsSuccess

- **Given** 请求包含有效图片文件，Mock StudentLearningGrpcServiceClient.StageImageAsync 返回成功
- **When** 调用 POST /api/image/upload-part
- **Then** 返回 200，partId 非空

### UT-02 Upload_WithValidData_ReturnsSuccess

- **Given** studentId="student-1"，partIds=["part1","part2"]，Mock StudentLearning 返回成功
- **When** 调用 POST /api/image/upload
- **Then** 返回 200，Success=true，UploadRecordId="record-1"，ImageCount=2

### UT-03 MissingStudentId_Returns403WithoutLookup

- **Given** studentId 为空
- **When** 调用 POST /api/image/upload
- **Then** 返回 403 `STUDENT_FORBIDDEN`（`src/user_portal/backend/Tests/StudentOwnershipFilterTests.cs`）

### UT-04 CheckImages_WithValidData_ReturnsResults

- **Given** studentId 和 imageHashes 非空，Mock 返回 2 条结果
- **When** 调用 POST /api/image/check-images
- **Then** 返回 200，Results 有 2 条，第一条 Exists=true，第二条 Exists=false

### UT-05 UploadPart_WithEmptyFile_ReturnsBadRequest

- **Given** 请求未包含文件或文件为空
- **When** 调用 POST /api/image/upload-part
- **Then** 返回 400，"缺少图片文件"

### UT-06 UploadPart_WithOversizedFile_ReturnsBadRequest

- **Given** 图片文件超过 15MB
- **When** 调用 POST /api/image/upload-part
- **Then** 返回 400，"单张图片不能超过15MB"

### UT-07 UploadPart_WithStageImageFailure_ReturnsBadRequest

- **Given** StageImage gRPC 调用失败
- **When** 调用 POST /api/image/upload-part
- **Then** 返回 400，"图片保存失败，请重试"

### UT-08 Upload_WithInvalidPartId_ReturnsBadRequest

- **Given** partId 包含非字母数字字符
- **When** 调用 POST /api/image/upload
- **Then** 返回 400，"无效的上传片段标识"

### UT-09 Upload_WithGrpcFailure_ReturnsBadGateway

- **Given** Student Service gRPC 调用失败
- **When** 调用 POST /api/image/upload
- **Then** 返回 502

## 遗漏的测试场景

- 请求体读取失败的 upload-part 场景（InvalidDataException/IOException）
- Student Service gRPC 调用失败的 check-images 场景
- 缺少 imageHashes 的 check-images 场景

## client_hashes 透传相关说明

- `upload-part` 成功后会向 `IMemoryCache` 写入 `{stagingPath → sha256Hex}`（TTL=1h）。现有 UT-01 `UploadPart_WithValidFile_ReturnsSuccess` 因 `Program.cs` 注册了 `AddMemoryCache`，写缓存不会抛异常，断言（partId 非空）保持有效。
- `upload` 现有 UT-02 `Upload_WithValidData_ReturnsSuccess` 未预先缓存哈希，因此 `allHashesCached=false`，不填 `client_hashes`；mock 用 `It.IsAny<UploadImagesByPathsRequest>()` 匹配，断言保持有效。
- 验证 `client_hashes` 实际透传需在测试中先调 `upload-part` 写缓存再调 `upload`，或直接在 `CustomWebApplicationFactory` 中注入 `IMemoryCache` 预置条目；当前不新增 BFF 端 UT，后端 `client_hashes` 行为由 student 服务 UT-46 ~ UT-49 覆盖。
