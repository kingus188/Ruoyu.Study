# 完成审核 — 设计说明 (DESIGN)

## 文件结构

```
backend/Controllers/MistakeController.cs   # CompleteReview
```

## 关键接口签名

```csharp
[HttpPost("complete-review")]
Task<IActionResult> CompleteReview(CompleteReviewApiRequest request, CancellationToken cancellationToken)
```

## 数据流

```
POST /api/mistake/complete-review { sourceUploadId }
  ├─ MistakeGrpcService.CompleteUploadReviewAsync
  ├─ [if success && studentId not empty]
  │   ├─ [if removedImagePaths.Count > 0]
  │   │   └─ StudentLearningGrpcService.RemoveImagesFromRecordAsync
  │   └─ StudentLearningGrpcService.DeleteUploadRecordAfterReviewAsync
  └─ 返回 { success, message }
```

## 依赖的外部服务

- Mistake Service: CompleteUploadReview
- Student Service (Learning): RemoveImagesFromRecord, DeleteUploadRecordAfterReview
