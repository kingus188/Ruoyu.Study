# 退回错题 — 设计说明 (DESIGN)

> ⚠️ 共享逻辑（端点实现、DTO、ISubjectResolver 接口）已迁入 [MistakeReviewBff.Shared 共享库](../../../../../../services/ruoyu.common/docs/bff-shared/MistakeReviewBff.md)。本文档保留教师侧 BFF 数据流与前端设计说明；其中 `backend/Controllers/MistakeController.cs` 引用已过期，实际实现在共享库 `MistakeReviewController.cs`。

## 文件结构

```
backend/Controllers/MistakeController.cs   # ReturnMistake
```

## 关键接口签名

```csharp
[HttpPost("{id}/return")]
Task<IActionResult> ReturnMistake(string id, [FromBody] ReturnMistakeRequest request, CancellationToken cancellationToken)
```

## 数据流

```
POST /api/mistake/{id}/return?studentId=xxx { returnReason }
  ├─ MistakeGrpcService.GetMistakeItemAsync → sourceUploadId
  ├─ MistakeGrpcService.DeleteMistakeItemAsync
  ├─ StudentLearningGrpcService.MarkUploadRecordAsReturnedAsync
  └─ 返回 { success: true, message: "退回成功" }
```

## 依赖的外部服务

- Mistake Service: GetMistakeItem, DeleteMistakeItem
- Student Service (Learning): MarkUploadRecordAsReturned
