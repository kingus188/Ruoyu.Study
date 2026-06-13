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

## 科目权限校验

ReviewItem 和 BatchReview 在执行审核操作前，必须校验教师是否有权审核该错题的科目：

1. **获取教师科目**：通过 `TeacherDbService.GetSubjectsByUserId` 获取当前教师的科目列表
2. **无科目教师**：若教师未分配任何科目，直接返回失败（"教师未分配科目，无法审核"）
3. **请求中包含 Subject**：若请求中提供了 Subject 字段，直接校验是否在教师科目列表中
4. **请求中未包含 Subject**：通过 `GetMistakeItemAsync` 获取错题的科目信息后再校验
5. **权限不足**：ReviewItem 返回 `{ success: false, message: "您没有该科目的审核权限" }`；BatchReview 将该条目标记为 failed

此校验确保教师只能审核自己负责科目的错题，防止跨科目越权审核。

## 数据流 — 单条确认

```
POST /api/mistake/review-item { id, reviewStatus: 2 }
  ├─ 校验教师科目权限
  ├─ MistakeGrpcService.ReviewMistakeItemAsync → success + removedImagePaths
  ├─ [if removedImagePaths.Count > 0]
  │   ├─ StudentLearningGrpcService.RemoveImagesFromRecordAsync
  │   └─ StudentLearningGrpcService.DeleteUploadRecordAfterReviewAsync
  └─ 返回 { success: true }
```

## 数据流 — 单条驳回

```
POST /api/mistake/review-item { id, reviewStatus: 3 }
  ├─ 校验教师科目权限
  ├─ MistakeGrpcService.ReviewMistakeItemAsync → success
  ├─ MistakeGrpcService.DeleteMistakeItemAsync
  ├─ MistakeGrpcService.GetMistakeItemsByUploadAsync → remaining items
  ├─ [if remaining.Count == 0]
  │   └─ StudentLearningGrpcService.MarkUploadRecordAsReturnedAsync
  └─ 返回 { success: true }
```

## 依赖的外部服务

- Mistake Service: ReviewMistakeItem, DeleteMistakeItem, GetMistakeItemsByUpload, GetMistakeItem
- Student Service (Learning): RemoveImagesFromRecord, DeleteUploadRecordAfterReview, MarkUploadRecordAsReturned

## 设计决策：BatchReview 逐项处理 vs CompleteUploadReview

BatchReview 当前采用**逐项处理**模式，而非先审核全部再调用 `CompleteUploadReview`。原因如下：

1. **部分成功语义**：逐项处理允许部分条目审核成功、部分失败，返回 `processedCount` 和 `failedIds`；CompleteUploadReview 是全量操作，无法支持部分成功
2. **即时清理**：每条确认/驳回后立即执行对应清理（RemoveImagesFromRecord + DeleteUploadRecordAfterReview 或 DeleteMistakeItem + MarkUploadRecordAsReturned），避免批量操作中途失败导致数据不一致
3. **权限粒度**：逐项处理支持按科目权限校验，无权限的条目跳过而不阻塞其他条目
4. **CompleteUploadReview 仍可用**：`POST /api/mistake/complete-review` 接口保留，用于前端在审核完一个上传的所有条目后手动触发全量清理
