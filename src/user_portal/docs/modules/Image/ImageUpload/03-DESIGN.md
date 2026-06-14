# 图片上传 — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
backend/
├── Controllers/
│   └── ImageController.cs         # upload-part, upload, check-images
├── Models/
│   └── AuthModels.cs              # ImageUploadCommitRequest, ImageUploadResponse, CheckImagesRequest/Response, DuplicateImageInfoItem, ImageExistenceResultItem
└── Program.cs                     # StudentLearningGrpcServiceClient 注册, MistakeGrpcServiceClient 注册, FormOptions 配置
```

## 关键接口签名和数据结构定义

```csharp
[Route("api/image")]
public class ImageController : ControllerBase
{
    [HttpPost("upload-part")] [RequestSizeLimit(20 * 1024 * 1024)]
    Task<IActionResult> UploadPart();

    [HttpPost("upload")]
    Task<IActionResult> Upload(ImageUploadCommitRequest request, CancellationToken ct);

    [HttpPost("check-images")]
    Task<IActionResult> CheckImages(CheckImagesRequest request, CancellationToken ct);
}

// 请求/响应模型
public class ImageUploadCommitRequest { string StudentId; List<string> PartIds; }
public class ImageUploadResponse { bool Success; string Message; string UploadRecordId; int ImageCount; List<DuplicateImageInfoItem> Duplicates; }
public class CheckImagesRequest { string StudentId; List<string> ImageHashes; }
public class CheckImagesResponse { List<ImageExistenceResultItem> Results; }
public class DuplicateImageInfoItem { int ImageIndex; string UploadRecordId; string CreatedAt; }
public class ImageExistenceResultItem { int ImageIndex; bool Exists; string UploadRecordId; string CreatedAt; }
```

## 依赖的数据库表/字段/索引

无。本服务不拥有数据库。上传记录由 Student Service 管理。

## 数据流/调用链

```
阶段 1: POST /api/image/upload-part
  → ImageController.UploadPart()
    → Request.ReadFormAsync() 读取文件
    → StudentLearningGrpcServiceClient.StageImageAsync(partId, imageData, contentType)
    → 返回 { partId, ossPath, size }

阶段 2: POST /api/image/upload
  → ImageController.Upload()
    → 校验 studentId, partIds
    → 校验 partId 格式（仅字母数字）
    → 构建 stagingPaths 列表
    → StudentLearningGrpcService.UploadImagesByPathsAsync(studentId, stagingPaths)
    → 映射响应（含 duplicates）
    → 返回 ImageUploadResponse

查重: POST /api/image/check-images
  → ImageController.CheckImages()
    → StudentLearningGrpcService.CheckImagesExistAsync(studentId, imageHashes)
    → 映射响应
    → 返回 CheckImagesResponse
```

## 关键设计决策和取舍理由

1. **两阶段上传**：前端逐张通过 gRPC StageImage 暂存到 Student Service 的 staging 区域，最后一次性提交。BFF 层不持有 OSS 凭证，所有 OSS 操作由后端服务代理。
2. **partId 格式校验**：`partId.All(c => char.IsLetterOrDigit(c))` 防止路径注入攻击。
3. **失败清理**：gRPC 调用失败时，staging 文件仍在 Student Service 的 OSS 中，由后端服务负责生命周期管理。
4. **staging 路径格式**：`uploads/staging/{partId}/upload.jpg`，由 Student Service 负责从 staging 移动到正式路径。
