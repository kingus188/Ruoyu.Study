# 图片上传 — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
backend/
├── Controllers/
│   └── ImageController.cs         # upload-part, upload, check-images
├── Models/
│   └── AuthModels.cs              # ImageUploadCommitRequest, ImageUploadResponse, CheckImagesRequest/Response, DuplicateImageInfoItem, ImageExistenceResultItem
└── Program.cs                     # StudentLearningGrpcServiceClient 注册, MistakeGrpcServiceClient 注册, FormOptions 配置, AddMemoryCache 注册
```

## 关键接口签名和数据结构定义

```csharp
[Route("api/image")]
public class ImageController : ControllerBase
{
    // 注入：StudentLearningGrpcServiceClient, MistakeGrpcServiceClient, ILogger<ImageController>, IMemoryCache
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
    → Request.ReadFormAsync() 读取文件 → MemoryStream → imageData (byte[])
    → hashHex = SHA256.HashData(imageData) → ToHexString().ToLowerInvariant()   # 顺手算哈希
    → StudentLearningGrpcServiceClient.StageImageAsync(imageData, contentType)
    → 若 gRPC 成功：_memoryCache.Set(stagingPath, hashHex, TTL=1h)              # 进程内缓存
    → 返回 { partId, ossPath, size }   # 哈希不暴露给前端

阶段 2: POST /api/image/upload
  → ImageController.Upload()
    → 校验 studentId, partIds
    → 校验 partId 格式（仅字母数字）
    → 构建 stagingPaths 列表
    → 逐个从 _memoryCache 读取 hashHex：
        - 全部命中 → allHashesCached=true，收集到 clientHashes
        - 任一缺失 → allHashesCached=false（BFF 重启/TTL 过期，走兜底）
    → StudentLearningGrpcService.UploadImagesByPathsAsync(studentId, stagingPaths, client_hashes?)
        - allHashesCached 时 grpcRequest.ClientHashes.AddRange(clientHashes)
        - 否则不填 client_hashes（后端兜底下载 staging 算哈希）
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
5. **BFF 侧算哈希并缓存（方案 C）**：`upload-part` 已经把图片字节读进内存（要转发给 gRPC StageImage），顺手用 `System.Security.Cryptography.SHA256.HashData` 算哈希几乎零额外成本。以 `stagingPath` 为 key 写入 `IMemoryCache`（TTL=1h），`upload` 时透传给后端 gRPC `client_hashes`，后端据此跳过 staging 回下载。哈希不暴露给前端、不写日志、不落盘。
6. **全有或全无的 client_hashes 透传**：仅当本次 `upload` 的所有 `stagingPath` 都在缓存命中时才填 `client_hashes`；任一缺失即发送空列表，由后端兜底回下载全部 staging。该策略与后端"clientHashes 数量匹配才采用，否则回退下载"的兜底逻辑对齐，避免部分命中时的索引错位风险。
7. **IMemoryCache 跨请求共享**：`AddMemoryCache` 注册为 Singleton，`ImageController` 与 `UploadRecordController` 共享同一缓存实例，使 `upload-part` 写入的哈希在 `upload` / `append-images`（即便落在不同控制器实例）中可读。
