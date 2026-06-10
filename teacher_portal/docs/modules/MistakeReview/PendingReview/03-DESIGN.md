# 待审核列表 — 设计说明 (DESIGN)

## 文件结构

```
backend/Controllers/MistakeController.cs   # PendingReviews, PendingItems
backend/Database/TeacherDbService.cs      # GetSubjectsByUserId
```

## 关键接口签名

```csharp
[HttpGet("pending-reviews")]
Task<IActionResult> PendingReviews(CancellationToken cancellationToken)

[HttpGet("pending-items")]
Task<IActionResult> PendingItems(CancellationToken cancellationToken)
```

## 数据流

```
GET /api/mistake/pending-reviews
  ├─ TeacherDbService.GetSubjectsByUserId → 教师科目
  ├─ MistakeGrpcService.GetPendingReviewUploadsAsync(subjects)
  └─ 映射为 PendingReviewUploadItem 列表

GET /api/mistake/pending-items
  ├─ TeacherDbService.GetSubjectsByUserId → 教师科目
  ├─ MistakeGrpcService.GetPendingReviewUploadsAsync(subjects)
  ├─ 逐个 MistakeGrpcService.GetMistakeItemsByUploadAsync
  ├─ 过滤 ReviewStatus == PendingReview
  ├─ 按 SourceUploadId 去重
  └─ 内存分页
```

## 依赖的外部服务

- Mistake Service: GetPendingReviewUploads, GetMistakeItemsByUpload
- 数据库: teacher_subjects（教师科目）
