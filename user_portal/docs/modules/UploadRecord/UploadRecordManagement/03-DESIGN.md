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
    → StudentLearningGrpcService.AppendImagesToRecord(recordId, studentId, stagingPaths)
    → 返回 AppendImagesResponse
```

## 关键设计决策和取舍理由

1. **状态映射**：gRPC 的 5 种 UploadStatus 映射为 Portal 的 4 种显示状态（Pending 和 Processing 合并为 "processing"），简化前端展示。
2. **category=pending 合并查询**：前端需要同时展示 pending/processing/failed 三种状态，当前实现分别查询 status=1,2,4 后合并，共 3 次 gRPC 调用。**已知限制**：Student Service gRPC 接口不支持多状态查询，3 次调用是当前唯一可行方式。**优化方向**：待 Student Service 提供批量状态查询接口后，可合并为单次调用。
3. **追加图片的 staging 路径**：使用 `uploads/staging/{partId}/upload.jpg`，与 ImageUpload 的 staging 路径一致。之前实现曾使用 `mistakes/staging/` 前缀（已修正），统一为 `uploads/staging/` 确保 Student Service 能正确识别和提交暂存文件。
4. **删除记录时 DeleteOssFiles=true**：用户删除记录时同时清理 OSS 文件，避免孤立文件。
