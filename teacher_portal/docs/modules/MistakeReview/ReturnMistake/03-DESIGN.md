# 退回错题 — 设计说明 (DESIGN)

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
