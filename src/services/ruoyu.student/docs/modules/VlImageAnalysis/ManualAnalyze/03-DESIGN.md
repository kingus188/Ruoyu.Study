# ManualAnalyze — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
src/services/ruoyu.student/
├── src/
│   ├── Service/
│   │   └── StudentManagementGrpcServiceImpl.cs  # AnalyzeUploadRecord 实现
│   ├── Host/Services/VlImageAnalysis/
│   │   └── VlUploadAnalyzer.cs                  # 分析器实现（共享）
│   └── Contract/Protos/
│       └── student.proto                         # gRPC 定义
└── docs/modules/VlImageAnalysis/ManualAnalyze/           # 本文档所在目录
    ├── 01-FEATURE.md
    ├── 02-SPEC.md
    ├── 03-DESIGN.md
    ├── 04-TASKS.md
    ├── 05-TESTS.md
    └── 06-CONVENTIONS.md
```

## 关键接口签名和数据结构定义

### gRPC 定义

```protobuf
// src/Contract/Protos/student.proto
rpc AnalyzeUploadRecord(AnalyzeUploadRecordRequest)
    returns (AnalyzeUploadRecordResponse);

message AnalyzeUploadRecordRequest {
  string record_id = 1;
}

message AnalyzeImageGroup {
  repeated int32 image_indices = 1;
  int32 subject = 2;
  int32 grade = 3;
  string description = 4;
}

message AnalyzeUploadRecordResponse {
  bool success = 1;
  string error_message = 2;
  string raw_response = 3;
  repeated AnalyzeImageGroup groups = 4;
  bool skipped = 5;
}
```

### 服务方法签名

```csharp
// src/Service/StudentManagementGrpcServiceImpl.cs
public override async Task<AnalyzeUploadRecordResponse> AnalyzeUploadRecord(
    AnalyzeUploadRecordRequest request,
    ServerCallContext context)
```

### 注入的外部依赖

```csharp
// 构造函数中的相关依赖
public StudentManagementGrpcServiceImpl(
    ...
    IImageUploadRecordRepository uploadRecordRepository,
    ...
    IUploadAnalyzer uploadAnalyzer)
```

- `IImageUploadRecordRepository`：查询上传记录
- `IUploadAnalyzer`：调用 VL 分析器（与 Worker 共享同一实例）

## 数据流描述（步骤序列）

### 手动分析流程 (`AnalyzeUploadRecord`)

1. 校验 `request.RecordId` 是否为有效 GUID → 无效则抛出 `RpcException(StatusCode.InvalidArgument, "Invalid record_id format")`。
2. 调用 `_uploadRecordRepository.GetByIdAsync(recordId)` 查询记录 → 不存在则抛出 `RpcException(StatusCode.NotFound, "Upload record not found")`。
3. 检查 `record.ImagePaths` 是否为空或 null → 空则返回 `{ Success=true, Skipped=true, ErrorMessage="该记录没有图片" }`。
4. 调用 `_uploadAnalyzer.AnalyzeAsync(record.StudentId, record.ImagePaths)` 进行分析。
5. 构造响应：
   - `Success=true`
   - `Skipped=analysisResult.Skipped`
   - `RawResponse=analysisResult.RawResponse ?? ""`
   - 遍历 `analysisResult.Groups`，转换为 `AnalyzeImageGroup`（`ImageIndices`、`Subject`、`Grade`、`Description`）。
6. 分析异常时返回 `{ Success=false, ErrorMessage=ex.Message }`。
7. **不修改**记录状态，**不调用** Mistake 服务。

## 错误处理策略

- **无效 record_id**：抛出 `RpcException(StatusCode.InvalidArgument)`，由 gRPC 框架返回错误响应。
- **记录不存在**：抛出 `RpcException(StatusCode.NotFound)`，由 gRPC 框架返回错误响应。
- **无图片**：返回 `Success=true, Skipped=true`，不抛异常。
- **分析器异常**：捕获异常，返回 `Success=false, ErrorMessage=ex.Message`，不抛异常到 gRPC 层。
- **设计原则**：手动分析不应影响记录状态，所有异常应在服务方法内处理。

## 依赖的外部模块接口

| 接口 | 提供能力 | 所在模块 |
| --- | --- | --- |
| `IImageUploadRecordRepository` | `GetByIdAsync(Guid id)` 查询记录 | `Ruoyu.Study.Student.Domain.Repositories` |
| `IUploadAnalyzer` | `AnalyzeAsync(studentId, imagePaths)` 分析图片 | `Ruoyu.Study.Student.Domain.Services` |

## 可测试性设计

- **依赖注入接口化**：`IImageUploadRecordRepository`、`IUploadAnalyzer` 通过构造函数注入，可被 Moq 替换。
- **gRPC 测试**：可直接调用 `AnalyzeUploadRecord` 方法，传入 `AnalyzeUploadRecordRequest` 和 Mock `ServerCallContext`。
- **失败路径可触发**：Moq 的 `ThrowsAsync` 可模拟分析器异常；Moq 的 `ReturnsAsync` 可返回 null 模拟记录不存在。
