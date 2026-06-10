# MistakeIntegration — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
backend/ruoyu.student/
├── src/
│   └── Host/Services/VlImageAnalysis/
│       ├── IMistakeSubmitter.cs             # 接口定义 + GrpcMistakeSubmitter 实现
│       └── UploadAnalysisWorker.cs          # 调用方
└── docs/modules/VlImageAnalysis/MistakeIntegration/  # 本文档所在目录
    ├── 01-FEATURE.md
    ├── 02-SPEC.md
    ├── 03-DESIGN.md
    ├── 04-TASKS.md
    ├── 05-TESTS.md
    └── 06-CONVENTIONS.md

backend/ruoyu.mistake/                       # Mistake 服务端（跨项目）
├── src/Service/
│   └── MistakeServiceImpl.cs                # SubmitMistakeUpload 服务端实现
└── src/Contract/Protos/
    └── mistake.proto                         # gRPC 定义
```

## 关键接口签名和数据结构定义

### 提交器接口

```csharp
// src/Host/Services/VlImageAnalysis/IMistakeSubmitter.cs
public interface IMistakeSubmitter
{
    Task<SubmitMistakeUploadResponse> SubmitMistakeUploadAsync(
        string studentId,
        int subject,
        int grade,
        IReadOnlyList<string> imagePaths,
        string? comments,
        string sourceUploadId,
        CancellationToken cancellationToken);
}
```

### gRPC 客户端实现

```csharp
// src/Host/Services/VlImageAnalysis/IMistakeSubmitter.cs
public class GrpcMistakeSubmitter : IMistakeSubmitter
{
    private readonly MistakeGrpcService.MistakeGrpcServiceClient _client;

    public GrpcMistakeSubmitter(MistakeGrpcService.MistakeGrpcServiceClient client)
    {
        _client = client;
    }

    public async Task<SubmitMistakeUploadResponse> SubmitMistakeUploadAsync(
        string studentId,
        int subject,
        int grade,
        IReadOnlyList<string> imagePaths,
        string? comments,
        string sourceUploadId,
        CancellationToken cancellationToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(30));

        var request = new SubmitMistakeUploadRequest
        {
            StudentId = studentId,
            Subject = subject,
            Grade = grade,
            Comments = comments ?? string.Empty,
            SourceUploadId = sourceUploadId
        };
        request.ImagePaths.AddRange(imagePaths);
        return await _client.SubmitMistakeUploadAsync(request, cancellationToken: cts.Token);
    }
}
```

### gRPC 消息定义

```protobuf
// ruoyu.mistake/src/Contract/Protos/mistake.proto
rpc SubmitMistakeUpload(SubmitMistakeUploadRequest) returns (SubmitMistakeUploadResponse);

message SubmitMistakeUploadRequest {
  string student_id = 1;
  int32 subject = 2;
  int32 grade = 3;
  repeated string image_paths = 4;
  string comments = 5;
  string source_upload_id = 6;
}

message SubmitMistakeUploadResponse {
  bool success = 1;
  string error_message = 2;
  repeated string created_item_ids = 3;
}
```

### 依赖注入注册

```csharp
// Program.cs (student)
builder.Services.AddSingleton<IMistakeSubmitter, GrpcMistakeSubmitter>();
builder.Services.AddGrpcClient<MistakeGrpcService.MistakeGrpcServiceClient>(options =>
{
    options.Address = new Uri("https://mistake-service:5001");
});
```

### 注入的外部依赖

```csharp
// 构造函数签名
public GrpcMistakeSubmitter(MistakeGrpcService.MistakeGrpcServiceClient client)
```

- `MistakeGrpcService.MistakeGrpcServiceClient`：gRPC 客户端，由 `AddGrpcClient` 注册

## 数据流描述（步骤序列）

### 错题提交流程

1. Worker 调用 `IMistakeSubmitter.SubmitMistakeUploadAsync`，传入分组信息。
2. `GrpcMistakeSubmitter` 构造 `SubmitMistakeUploadRequest`：
   - `StudentId = studentId`
   - `Subject = subject`
   - `Grade = grade`
   - `ImagePaths.AddRange(imagePaths)`
   - `Comments = comments ?? string.Empty`
   - `SourceUploadId = sourceUploadId`
3. 调用 `_client.SubmitMistakeUploadAsync(request, cancellationToken: ct)`。
4. Mistake 服务端接收请求：
   - 检查 `source_upload_id` 是否已存在 mistake_item → 若存在则直接返回现有列表（幂等）。
   - 创建新的 mistake_item → 返回 `success=true` 和 `created_item_ids`。
5. 返回 `SubmitMistakeUploadResponse` 给 Worker。

### 调用链

```
UploadAnalysisWorker
  ↓ (逐组调用)
IMistakeSubmitter.SubmitMistakeUploadAsync
  ↓
GrpcMistakeSubmitter（gRPC 客户端）
  ↓
Mistake 服务端 MistakeServiceImpl.SubmitMistakeUpload
  ↓
MistakeDomainService.CreateMistakeItems（创建错题条目）
```

## 错误处理策略

- **gRPC 调用失败**：`RpcException` 向上传播到 Worker，由 Worker 捕获并记录 Error 日志。
- **Mistake 服务返回 `success=false`**：Worker 记录 Warning 日志，继续处理下一个分组。
- **comments 为 null**：传空字符串给 Mistake 服务，不抛异常。
- **imagePaths 为空**：Worker 层在调用前已过滤（`selectedImagePaths.Count == 0` 则跳过），不会传入空列表。

## 依赖的外部模块接口

| 接口 | 提供能力 | 所在模块 |
| --- | --- | --- |
| `MistakeGrpcService.MistakeGrpcServiceClient` | `SubmitMistakeUploadAsync` gRPC 调用 | `Ruoyu.Study.Mistake.Contract.Protos` |

## 可测试性设计

- **依赖注入接口化**：`IMistakeSubmitter` 接口可被 Moq 替换；`GrpcMistakeSubmitter` 的 `MistakeGrpcServiceClient` 通过构造函数注入。
- **Worker 层测试**：Mock `IMistakeSubmitter` 即可测试 Worker 的错题提交逻辑，无需真实 gRPC 客户端。
- **GrpcMistakeSubmitter 测试**：Mock `MistakeGrpcServiceClient`（使用 gRPC 测试辅助工具）或通过集成测试验证。
