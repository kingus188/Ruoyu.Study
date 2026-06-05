# 与 Mistake 服务集成 - 设计文档

## 1. 概述

VL 图片分析完成后，Student 服务需要将分析结果分发为错题记录。错题的创建和管理由 Mistake 服务负责，Student 服务通过 gRPC 调用 Mistake 服务的接口完成分发。

## 2. 集成架构

```
Student 服务                          Mistake 服务
┌─────────────────┐                  ┌──────────────────────┐
│ UploadAnalysis   │                  │ MistakeGrpcService   │
│ Worker           │                  │                      │
│       │          │   gRPC           │  SubmitMistakeUpload │
│       ▼          │ ──────────────►  │  CreateEvenIfExists  │
│ IMistakeSubmitter│                  │                      │
│       │          │                  │  返回:               │
│ GrpcMistake      │  ◄────────────── │  createdItemIds      │
│ Submitter        │                  │                      │
└─────────────────┘                  └──────────────────────┘
```

## 3. IMistakeSubmitter 接口

Student 服务内部定义了 `IMistakeSubmitter` 接口，封装对 Mistake 服务的调用：

```csharp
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

### 3.1 参数说明

| 参数 | 类型 | 说明 |
|------|------|------|
| studentId | string | 学生唯一标识 |
| subject | int | 学科编号（1-9） |
| grade | int | 年级编号（1-12） |
| imagePaths | IReadOnlyList\<string\> | 图片 OSS 路径列表 |
| comments | string? | 备注（可为空） |
| sourceUploadId | string | 来源上传记录 ID |
| cancellationToken | CancellationToken | 取消令牌 |

### 3.2 返回值

| 字段 | 类型 | 说明 |
|------|------|------|
| Success | bool | 是否成功 |
| ErrorMessage | string | 失败时的错误信息 |
| CreatedItemIds | List\<string\> | 创建的错题 ID 列表 |

## 4. GrpcMistakeSubmitter 实现

`GrpcMistakeSubmitter` 是 `IMistakeSubmitter` 的 gRPC 实现，封装了与 Mistake 服务的通信：

```csharp
public class GrpcMistakeSubmitter : IMistakeSubmitter
{
    private readonly MistakeGrpcService.MistakeGrpcServiceClient _client;

    public async Task<SubmitMistakeUploadResponse> SubmitMistakeUploadAsync(...)
    {
        var request = new SubmitMistakeUploadRequest
        {
            StudentId = studentId,
            Subject = subject,
            Grade = grade,
            Comments = comments ?? string.Empty,
            SourceUploadId = sourceUploadId
        };
        request.ImagePaths.AddRange(imagePaths);
        return await _client.SubmitMistakeUploadAsync(request, cancellationToken: cancellationToken);
    }
}
```

## 5. 调用流程

### 5.1 自动分发（Worker 调用）

```
1. VL 分析返回 AnalysisResult.Groups
2. 遍历每个 group:
   a. 按 group.ImageIndices 筛选 record.ImagePaths → selectedImagePaths
   b. comments = group.Description ?? record.Comments ?? ""
   c. 调用 mistakeSubmitter.SubmitMistakeUploadAsync(
        studentId: record.StudentId,
        subject: group.Subject,
        grade: group.Grade,
        imagePaths: selectedImagePaths,
        comments: comments,
        sourceUploadId: record.Id.ToString(),
        cancellationToken)
   d. 成功 → 记录日志，继续下一组
   e. 失败 → 记录警告，继续下一组（不中断）
3. 全部组处理完毕后标记上传记录为 Completed
```

### 5.2 手动分发（管理端调用）

管理端通过 `OssUploadRecordController.AssignUploadRecord` 直接调用 Mistake 服务的 gRPC 接口，不经过 IMistakeSubmitter。

```
1. 管理员提交指派请求（含多个 assignment）
2. 遍历每个 assignment:
   a. 按 assignment.ImageIndices 筛选图片路径
   b. 构建 SubmitMistakeUploadRequest（CreateEvenIfExists=true）
   c. 直接调用 _mistakeClient.SubmitMistakeUploadAsync
3. 标记上传记录为 Completed
```

## 6. Mistake 服务的 SubmitMistakeUpload 接口

### 6.1 gRPC 请求

```protobuf
message SubmitMistakeUploadRequest {
  string student_id = 1;
  int32 subject = 2;
  int32 grade = 3;
  repeated string image_paths = 4;
  string comments = 5;
  string source_upload_id = 6;
  bool create_even_if_exists = 7;
}
```

### 6.2 gRPC 响应

```protobuf
message SubmitMistakeUploadResponse {
  bool success = 1;
  string error_message = 2;
  repeated string created_item_ids = 3;
}
```

### 6.3 服务端校验规则

| 字段 | 校验规则 |
|------|----------|
| student_id | 不能为空 |
| subject | 必须在 1-9 范围内 |
| grade | 必须在 1-12 范围内 |
| source_upload_id | 不能为空 |
| image_paths | 至少包含一张图片 |

### 6.4 去重逻辑

- 当 `create_even_if_exists=false`（默认）：如果 source_upload_id 已存在关联错题，跳过创建，返回已有错题
- 当 `create_even_if_exists=true`：跳过去重检查，直接创建新错题

**Worker 调用时固定传 `create_even_if_exists=true`**，因为一次上传可能包含多道错题，需要创建多条记录。

## 7. 服务注册

```csharp
// 在 Program.cs 中
services.AddSingleton<IMistakeSubmitter, GrpcMistakeSubmitter>();
```

Mistake 服务的 gRPC 客户端通过 `GrpcClientFactory` 自动注入。

## 8. 错误处理

| 场景 | 处理方式 |
|------|----------|
| gRPC 调用超时 | 抛出 RpcException，Worker 捕获后记录错误 |
| Mistake 服务返回 Success=false | 记录警告日志，继续处理其他分组 |
| Mistake 服务校验失败（InvalidArgument） | 抛出 RpcException，Worker 捕获后记录错误 |
| 网络不可达 | 抛出 HttpRequestException，Worker 捕获后记录错误 |

所有错误均不阻断其他分组的处理。