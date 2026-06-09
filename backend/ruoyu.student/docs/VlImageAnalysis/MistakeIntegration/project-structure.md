# 错题服务集成 - 项目结构文档

## 1. 代码结构

```
backend/ruoyu.student/
└── src/Host/Services/
    ├── IMistakeSubmitter.cs             # 接口定义
    └── GrpcMistakeSubmitter.cs          # gRPC 实现
```

ruoyu.mistake 项目中的实现：
```
backend/ruoyu.mistake/
└── src/Service/
    └── MistakeServiceImpl.cs            # SubmitMistakeUpload 服务端实现
```

## 2. 依赖注入

```csharp
// Program.cs (student)
builder.Services.AddSingleton<IMistakeSubmitter, GrpcMistakeSubmitter>();
builder.Services.AddGrpcClient<MistakeGrpcService.MistakeGrpcServiceClient>(options =>
{
    options.Address = new Uri("https://mistake-service:5001");
});
```

## 3. 调用流程

```
UploadAnalysisWorker
  ↓
IMistakeSubmitter.SubmitMistakeUploadAsync
  ↓
GrpcMistakeSubmitter（gRPC 客户端）
  ↓
Mistake 服务端 MistakeServiceImpl.SubmitMistakeUpload
  ↓
MistakeDomainService.CreateMistakeItems（创建错题条目）
```
