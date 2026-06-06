# UploadAnalysisWorker 后台处理流程 - 设计文档

## 1. 概述

UploadAnalysisWorker 是一个后台服务（BackgroundService），负责从队列中消费待处理的上传记录，调用 VL 分析器识别图片内容，并将结果分发为错题。

## 2. 队列机制

### 2.1 队列实现

使用 `System.Threading.Channels` 实现的内存队列：

- **类型**：`Channel<Guid>`，无界通道（Unbounded）
- **配置**：SingleReader=true（单消费者），SingleWriter=false（多生产者）
- **接口**：

| 方法 | 说明 |
|------|------|
| `Enqueue(Guid recordId)` | 将上传记录 ID 入队，非阻塞 |
| `DequeueAsync(CancellationToken)` | 从队列取出记录 ID，阻塞等待 |

### 2.2 入队时机

以下操作会将上传记录入队（仅当 VL 已配置时入队，未配置时 DomainService 直接标记 Completed）：

1. **学生上传图片**：`ImageUploadDomainService` 创建上传记录后，VL 已配置时入队；未配置时直接标记 Completed
2. **追加图片到已有记录**：追加图片后，VL 已配置时入队；未配置时直接标记 Completed
3. **重置记录状态**：管理员重置上传记录状态为 Pending 时入队
4. **服务启动恢复**：Worker 启动时，查询所有 Pending 状态的记录入队

## 3. 上传记录状态流转

```
Pending(1) → Processing(2) → Completed(3)
                           → Failed(4)
                           
Returned(5) ← 管理员退回操作
```

| 状态值 | 状态名 | 说明 |
|--------|--------|------|
| 1 | Pending | 待处理，等待 Worker 消费 |
| 2 | Processing | Worker 正在处理中 |
| 3 | Completed | 处理完成（成功或VL未配置，均标记为Completed） |
| 4 | Failed | 处理失败（异常导致） |
| 5 | Returned | 已退回 |

### 3.1 状态流转规则

- **Pending → Processing**：Worker 取出记录后立即标记，防止重复消费
- **Processing → Completed**：分析完成（VL 分析返回 skipped 或无分组时标记 Completed）
- **Processing → Failed**：分析过程抛出未捕获异常（如 VL API 调用失败）
- **Completed/Failed → Pending**：管理员重置状态后可重新入队

### 3.2 并发控制

- 使用乐观并发（EF Core DbUpdateConcurrencyException）防止多实例重复处理
- Worker 标记 Processing 时如果遇到并发冲突，跳过该记录
- 标记 Completed/Failed 时最多重试 3 次

## 4. Worker 处理流程

### 4.1 启动阶段

1. 检查 VL 是否已配置（ApiKey 是否存在）
   - 未配置：记录日志，Worker 仍运行但仅标记记录为 Completed
   - 已配置：记录日志，显示使用的模型名称
2. 恢复 Processing 状态的记录：将卡在 Processing 的记录重置为 Pending（最多100条）
3. 查询所有 Pending 状态的记录入队（最多1000条）

### 4.2 主循环

```
while (!cancellationToken.IsCancellationRequested)
{
    recordId = await queue.DequeueAsync(cancellationToken);
    await ProcessRecordAsync(recordId, cancellationToken);
}
```

### 4.3 单条记录处理（ProcessRecordAsync）

```
1. 获取记录
   - 记录不存在 → 跳过
   - 状态非 Pending → 跳过
   - 无图片 → 标记 Completed

2. 标记 Processing（乐观并发）
   - 并发冲突 → 跳过

3. VL 分析（如果已配置）
   - 调用 analyzer.AnalyzeAsync(studentId, imagePaths)
   - 分析过程为整体操作：任一图片加载失败或 API 调用失败，整体分析失败
   - skipped=true → 标记 Completed，等待手动处理
   - HasGroups=true → 逐组创建错题
   - HasGroups=false → 标记 Completed，等待手动处理

4. 逐组创建错题
   - 按 imageIndices 筛选图片路径
   - 调用 mistakeSubmitter.SubmitMistakeUploadAsync
   - 单组失败不影响其他组，记录警告日志

5. 标记 Completed
   - 最多重试 3 次（乐观并发）

6. 异常兜底
   - 未捕获异常 → 标记 Failed
```

### 4.4 VL 未配置时的行为

当 ApiKey 为空时：
- `ImageUploadDomainService` 在创建/追加上传记录时直接标记为 Completed，不入队
- Worker 仍正常运行，但不会收到这些记录
- 等待管理员手动处理

## 5. 服务注册

```csharp
// 队列（单例）
services.AddSingleton<IUploadAnalysisQueue, UploadAnalysisQueue>();

// VL 分析器配置
services.Configure<VlAnalyzerOptions>(configuration.GetSection("VlAnalyzer"));

// VL 分析器（单例，根据配置选择实现）
services.AddSingleton<IUploadAnalyzer>(sp =>
{
    var options = sp.GetRequiredService<IOptions<VlAnalyzerOptions>>().Value;
    if (options.IsConfigured)
    {
        // 返回 VlUploadAnalyzer
    }
    return new PlaceholderUploadAnalyzer(); // 占位实现，返回 skipped=true
});

// HTTP 客户端
services.AddHttpClient("VlAnalyzer");

// Worker（仅 PostgreSQL 环境启用）
if (isPostgreSql)
{
    services.AddHostedService<UploadAnalysisWorker>();
}

// 错题提交器
services.AddSingleton<IMistakeSubmitter, GrpcMistakeSubmitter>();
```

## 6. 与 Mistake 服务的集成

Worker 通过 `IMistakeSubmitter` 接口调用 Mistake 服务的 gRPC 接口：

### 6.1 IMistakeSubmitter 接口

| 方法 | 说明 |
|------|------|
| `SubmitMistakeUploadAsync(studentId, subject, grade, imagePaths, comments, sourceUploadId, cancellationToken)` | 提交错题 |

### 6.2 调用参数映射

| Worker 数据 | Mistake 参数 |
|-------------|-------------|
| `record.StudentId` | `studentId` |
| `group.Subject` | `subject` |
| `group.Grade` | `grade` |
| `selectedImagePaths`（按 group.ImageIndices 筛选） | `imagePaths` |
| `group.Description ?? record.Comments` | `comments` |
| `record.Id.ToString()` | `sourceUploadId` |

### 6.3 GrpcMistakeSubmitter

封装了 MistakeGrpcServiceClient，将参数映射为 `SubmitMistakeUploadRequest` protobuf 消息。

## 7. 异常处理

| 异常类型 | 处理方式 |
|----------|----------|
| OperationCanceledException | Worker 优雅退出 |
| DbUpdateConcurrencyException | 跳过当前记录（被其他实例处理） |
| VL API 调用失败（抛异常） | 标记 Failed，记录错误日志 |
| VL 分析返回 skipped/无分组 | 标记 Completed，等待手动处理 |
| 单组错题创建失败 | 记录警告，继续处理其他组 |
| 未捕获异常 | 标记 Failed，记录错误日志 |

## 8. DispatchRetryWorker 分发重试后台服务（已禁用）

### 8.1 概述

DispatchRetryWorker 原本设计用于重试失败的错题分发任务，但该功能已被禁用。

### 8.2 禁用原因

由于系统采用 VL 自动分析 + 管理员手动分配的模式，不再需要分发重试机制。

### 8.3 当前状态

- 代码保留但无实际功能
- 每次执行仅记录调试日志，不执行任何操作
- 未来如有需要可重新启用

```csharp
private async Task RetryPendingDispatchesAsync(CancellationToken cancellationToken)
{
    // 不再使用这个重试功能，因为现在由管理员手动分配
    _logger.LogDebug("Dispatch retry worker is disabled, no action taken");
    await Task.CompletedTask;
}
```