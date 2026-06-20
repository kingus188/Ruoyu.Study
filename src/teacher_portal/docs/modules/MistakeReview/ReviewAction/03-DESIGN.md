# 审核操作 — 设计说明 (DESIGN)

## 文件结构

```
backend/Controllers/MistakeController.cs   # ReviewItem
frontend/src/components/ReviewDetail.vue   # 审核详情抽屉
```

## 关键接口签名

```csharp
[HttpPost("review-item")]
Task<IActionResult> ReviewItem(Models.ReviewMistakeItemRequest request, CancellationToken cancellationToken)
```

## 科目权限校验

ReviewItem 在执行审核操作前，必须校验教师是否有权审核该错题的科目：

1. **获取教师科目**：通过 `TeacherDbService.GetSubjectsByUserId` 获取当前教师的科目列表
2. **无科目教师**：若教师未分配任何科目，直接返回失败（"教师未分配科目，无法审核"）
3. **请求中包含 Subject**：若请求中提供了 Subject 字段，直接校验是否在教师科目列表中
4. **请求中未包含 Subject**：通过 `GetMistakeItemAsync` 获取错题的科目信息后再校验
5. **权限不足**：返回 `{ success: false, message: "您没有该科目的审核权限" }`

此校验确保教师只能审核自己负责科目的错题，防止跨科目越权审核。

## 审核流程

教师在前端的操作流程：
1. 点击待审核条目 → 打开 ReviewDetail 抽屉
2. 查看完整图片、AI 生成的 root_cause（可编辑）、科目/年级（可编辑）
3. 点击"确认"或"驳回" → 调用 POST /api/mistake/review-item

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
