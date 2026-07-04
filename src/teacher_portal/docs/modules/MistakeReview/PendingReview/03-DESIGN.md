# 待审核列表 — 设计说明 (DESIGN)

> ⚠️ 共享逻辑（端点实现、DTO、ISubjectResolver 接口）已迁入 [MistakeReviewBff.Shared 共享库](../../../../../../services/ruoyu.common/docs/bff-shared/MistakeReviewBff.md)。本文档保留教师侧 BFF 数据流与前端设计说明；其中 `backend/Controllers/MistakeController.cs` 引用已过期，实际实现在共享库 `MistakeReviewController.cs`。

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
  ├─ MistakeGrpcService.GetPendingReviewUploadsAsync(subjects, page, size)
  └─ 映射为 PendingReviewUploadItem 列表

GET /api/mistake/pending-items
  ├─ TeacherDbService.GetSubjectsByUserId → 教师科目
  ├─ MistakeGrpcService.GetPendingReviewUploadsAsync(subjects) → 分页获取全部上传
  ├─ 使用 PendingCount 计算总数（避免获取全部条目）
  ├─ 跳过当前页之前的上传（无需获取其条目）
  ├─ 仅获取当前页范围内上传的条目
  ├─ 逐个 MistakeGrpcService.GetMistakeItemsByUploadAsync
  ├─ 过滤 ReviewStatus == PendingReview
  ├─ 按 SourceUploadId 去重
  └─ 收集到足够条目后提前终止
```

## 分页策略

`pending-items` 采用基于 PendingCount 的服务端分页：

1. **总数计算**：使用 `PendingReviewUploadDto.PendingCount` 求和，避免获取全部条目仅为了计数
2. **上传级跳过**：若某上传的全部条目都在当前页之前（`itemsSkipped + upload.PendingCount <= skipCount`），直接跳过该上传，不发起 `GetMistakeItemsByUploadAsync` 调用
3. **提前终止**：收集到足够条目（`itemsCollected >= pageSize`）后立即停止遍历
4. **限制**：总数基于 PendingCount 近似值，若 gRPC 返回的 PendingCount 与实际待审核条目数不一致（如去重差异），分页元数据可能略有偏差

## 依赖的外部服务

- Mistake Service: GetPendingReviewUploads, GetMistakeItemsByUpload
- 数据库: teacher_subjects（教师科目）
