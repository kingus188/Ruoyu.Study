# 审核操作 — 设计说明 (DESIGN)

## 文件结构

```
backend/Controllers/MistakeController.cs   # ReviewItem, BatchReview
```

## 关键接口签名

```csharp
[HttpPost("review-item")]
Task<IActionResult> ReviewItem(Models.ReviewMistakeItemRequest request, CancellationToken cancellationToken)

[HttpPost("batch-review")]
Task<IActionResult> BatchReview(BatchReviewRequest request, CancellationToken cancellationToken)
```

## 数据流 — 单条确认

```
POST /api/mistake/review-item { id, reviewStatus: 2 }
  ├─ MistakeGrpcService.ReviewMistakeItemAsync → success + removedImagePaths
  ├─ [if removedImagePaths.Count > 0]
  │   ├─ StudentLearningGrpcService.RemoveImagesFromRecordAsync
  │   └─ StudentLearningGrpcService.DeleteUploadRecordAfterReviewAsync
  └─ 返回 { success: true }
```

## 数据流 — 单条驳回

```
POST /api/mistake/review-item { id, reviewStatus: 3 }
  ├─ MistakeGrpcService.ReviewMistakeItemAsync → success
  ├─ MistakeGrpcService.DeleteMistakeItemAsync
  ├─ MistakeGrpcService.GetMistakeItemsByUploadAsync → remaining items
  ├─ [if remaining.Count == 0]
  │   └─ StudentLearningGrpcService.MarkUploadRecordAsReturnedAsync
  └─ 返回 { success: true }
```

## 依赖的外部服务

- Mistake Service: ReviewMistakeItem, DeleteMistakeItem, GetMistakeItemsByUpload
- Student Service (Learning): RemoveImagesFromRecord, DeleteUploadRecordAfterReview, MarkUploadRecordAsReturned
