# 上传分析 Worker - 项目结构文档

## 1. 代码结构

```
backend/ruoyu.student/
├── src/Host/Services/
│   ├── UploadAnalysisWorker.cs          # 后台 Worker
│   ├── IMistakeSubmitter.cs             # 错题提交接口
│   └── GrpcMistakeSubmitter.cs          # gRPC 实现
├── src/Domain/Services/
│   ├── IUploadAnalyzer.cs               # 分析器接口
│   ├── UploadAnalysisQueue.cs           # 内存队列
│   └── ImageUploadDomainService.cs      # 入队逻辑
└── src/Database/
    └── Repositories/
        └── ImageUploadRecordRepository.cs
```

## 2. 依赖注入

```csharp
// Program.cs
if (isPostgreSql)
{
    builder.Services.AddHostedService<UploadAnalysisWorker>();
    builder.Services.AddSingleton<IUploadAnalysisQueue, UploadAnalysisQueue>();
    builder.Services.AddSingleton<IMistakeSubmitter, GrpcMistakeSubmitter>();
    builder.Services.AddSingleton<IUploadAnalyzer, VlUploadAnalyzer>();
}
```

## 3. 流程

```
ImageUploadDomainService.EnqueueForAnalysisAsync
    → UploadAnalysisQueue.Enqueue
    → UploadAnalysisWorker.ExecuteAsync（后台循环）
        → IUploadAnalyzer.AnalyzeAsync
        → IMistakeSubmitter.SubmitMistakeUpload
        → ImageUploadRecordRepository.UpdateStatus
```
