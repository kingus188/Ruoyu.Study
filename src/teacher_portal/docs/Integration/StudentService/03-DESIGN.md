# Student Service 集成 — 设计说明

## 代码文件

```
backend/Controllers/AuthController.cs    # GetStudentsByIdentityAccountId (登录)
backend/Controllers/StudentController.cs # SetDefaultStudent
backend/Controllers/MistakeController.cs # MarkUploadRecordAsReturned, RemoveImagesFromRecord, DeleteUploadRecordAfterReview
backend/Program.cs                       # AddGrpcClient 注册
```

## gRPC 客户端注册

```csharp
builder.Services.AddGrpcClient<StudentManagementGrpcService.StudentManagementGrpcServiceClient>(...)
builder.Services.AddGrpcClient<StudentLearningGrpcService.StudentLearningGrpcServiceClient>(...)
```

## 关键设计决策

- Student Service 拆分为 Management 和 Learning 两个 gRPC 服务
- 审核后清理操作失败不阻塞主流程，保证教师操作体验
