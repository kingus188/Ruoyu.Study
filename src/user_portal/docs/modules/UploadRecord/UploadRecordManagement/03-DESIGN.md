# 上传记录管理 — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
backend/
├── Controllers/
│   └── UploadRecordController.cs  # pending/list, upload-record/list, upload-record/{id}, DELETE, append-images
├── Models/
│   └── AuthModels.cs              # PendingListResponse, PendingItem, UploadRecordListResponse, UploadRecordItem, UploadRecordDetailResponse, UploadRecordDeleteResponse, AppendImagesRequest, AppendImagesResponse
└── Program.cs                     # StudentLearningGrpcServiceClient 注册
```

## 关键接口签名和数据结构定义

```csharp
[Route("api")]
public class UploadRecordController : ControllerBase
{
    [HttpGet("pending/list")]
    Task<IActionResult> PendingList(CancellationToken ct);

    [HttpGet("upload-record/list")]
    Task<IActionResult> UploadRecordList(CancellationToken ct);

    [HttpGet("upload-record/{id}")]
    Task<IActionResult> GetUploadRecord(string id, CancellationToken ct);

    [HttpDelete("upload-record/{id}/image/{imageIndex}")]
    Task<IActionResult> DeleteImageFromRecord(string id, int imageIndex, CancellationToken ct);

    [HttpDelete("upload-record/{id}")]
    Task<IActionResult> DeleteUploadRecord(string id, CancellationToken ct);

    [HttpPost("upload-record/{id}/append-images")]
    Task<IActionResult> AppendImages(string id, AppendImagesRequest request, CancellationToken ct);

    [HttpPost("upload-record/{id}/resubmit")]
    Task<IActionResult> ResubmitUploadRecord(string id, CancellationToken ct);
}
```

## 依赖的数据库表/字段/索引

无。本服务不拥有数据库。上传记录由 Student Service 管理。

## 数据流/调用链

```
GET /api/pending/list
  → UploadRecordController.PendingList()
    → StudentLearningGrpcService.GetUploadRecords(studentId, status=0, page, pageSize)
    → 映射状态：gRPC UploadStatus → Portal 字符串 (processing/failed/returned/completed)
    → 计算 SortOrder：returned=0, failed=1, pending=2, processing=3
    → 按 SortOrder + CreatedAt 排序
    → 返回 PendingListResponse

GET /api/upload-record/list?category=pending
  → UploadRecordController.UploadRecordList()
    → if category=pending: 分别查询 status=1,2,4 合并结果
    → else: 查询 status=0 (全部)
    → 返回 UploadRecordListResponse

DELETE /api/upload-record/{id}
  → UploadRecordController.DeleteUploadRecord()
    → StudentLearningGrpcService.DeleteUploadRecord(recordId, studentId, deleteOssFiles=true)
    → 返回 UploadRecordDeleteResponse

DELETE /api/upload-record/{id}/image/{imageIndex}
  → UploadRecordController.DeleteImageFromRecord()
    → StudentLearningGrpcService.RemoveImageFromRecord(recordId, studentId, imageIndex)
    → 返回 { success, message, recordDeleted, imageCount }

POST /api/upload-record/{id}/append-images
  → UploadRecordController.AppendImages()
    → 校验 partId 格式
    → 构建 stagingPaths (uploads/staging/{partId}/upload.jpg)
    → 逐个从 IMemoryCache 读取 upload-part 阶段缓存的 sha256Hex：
        - 全部命中 → allHashesCached=true，收集到 clientHashes
        - 任一缺失 → allHashesCached=false（BFF 重启/TTL 过期，走兜底）
    → StudentLearningGrpcService.AppendImagesToRecord(recordId, studentId, stagingPaths, client_hashes?)
        - allHashesCached 时 grpcRequest.ClientHashes.AddRange(clientHashes)
        - 否则不填 client_hashes（后端兜底下载 staging 算哈希）
    → 返回 AppendImagesResponse

POST /api/upload-record/{id}/resubmit
  → UploadRecordController.ResubmitUploadRecord()
    → 校验 studentId 非空
    → StudentLearningGrpcService.GetUploadRecord(recordId, studentId)  // 先查询状态
    → if 记录不存在: 返回 success=false, "记录不存在或无权操作"
    → if 状态 != Returned: 返回 success=false, "记录状态不允许再次提交"
    → StudentLearningGrpcService.ResetUploadRecordStatus(recordId, studentId, TargetStatus=Pending)
    → 返回 { success, message }
```

## 关键设计决策和取舍理由

1. **状态映射**：gRPC 的 5 种 UploadStatus 映射为 Portal 的 4 种显示状态（Pending 和 Processing 合并为 "processing"），简化前端展示。
2. **category=pending 合并查询**：前端需要同时展示 pending/processing/failed 三种状态，当前实现使用单次 gRPC 调用（status=0 获取全部记录）+ 客户端过滤（HashSet{1,2,4}），将原来的 3 次 gRPC 调用优化为 1 次。由于 Student Service gRPC 接口不支持多状态查询，客户端过滤是最优方案。
3. **追加图片的 staging 路径**：使用 `uploads/staging/{partId}/upload.jpg`，与 ImageUpload 的 staging 路径一致。之前实现曾使用 `mistakes/staging/` 前缀（已修正），统一为 `uploads/staging/` 确保 Student Service 能正确识别和提交暂存文件。
4. **删除记录时 DeleteOssFiles=true**：用户删除记录时同时清理 OSS 文件，避免孤立文件。
5. **再次提交是状态重置而非新建记录**：调用 `ResetUploadRecordStatus` 把 `Returned`(5) 重置为 `Pending`(1)，复用现有记录 ID，避免因"重新上传"误用 `/api/image/upload` 接口产生重复记录。
6. **append-images 透传 client_hashes（方案 C）**：与 `ImageController.Upload` 一致，`append-images` 从共享的 `IMemoryCache`（`upload-part` 写入，key=stagingPath，TTL=1h）读取哈希并透传给后端 gRPC `client_hashes`，使后端免去 staging 回下载。任一 stagingPath 缓存缺失即发送空列表，由后端兜底。详见 `Image/ImageUpload/03-DESIGN.md`。
