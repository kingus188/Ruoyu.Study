# Mistake Service 集成 — 设计说明

## 代码文件

```
backend/Controllers/MistakeController.cs  # 所有 Mistake gRPC 调用
backend/Program.cs                        # AddGrpcClient 注册
```

## gRPC 客户端注册

```csharp
builder.Services.AddGrpcClient<MistakeGrpcService.MistakeGrpcServiceClient>(...)
```

## 关键设计决策

- ReviewMistakeItem 返回 removedImagePaths，由 Teacher Portal 决定是否调用 Student Service 清理
- 批量审核逐条处理，部分失败不影响其他条目
- 确认审核后检查上传记录下是否还有待审核条目，全部审核完则调用 CompleteUploadReview
