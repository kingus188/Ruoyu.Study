# 完成审核 — 设计说明 (DESIGN)

> ⚠️ 共享逻辑（端点实现、DTO、ISubjectResolver 接口）已迁入 [MistakeReviewBff.Shared 共享库](../../../../../../services/ruoyu.common/docs/bff-shared/MistakeReviewBff.md)。本文档保留教师侧 BFF 数据流与前端设计说明；其中 `backend/Controllers/MistakeController.cs` 引用已过期，实际实现在共享库 `MistakeReviewController.cs`。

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
