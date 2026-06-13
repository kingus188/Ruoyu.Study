# UploadAnalysisWorker — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
src/services/ruoyu.student/
├── src/
│   ├── Host/Services/VlImageAnalysis/
│   │   └── UploadAnalysisWorker.cs          # 后台 Worker 实现
│   └── Domain/Services/
│       ├── IUploadAnalyzer.cs               # 分析器接口
│       ├── VlAnalyzerOptions.cs             # 配置选项
│       └── UploadAnalysisQueue.cs           # 内存队列实现
├── test/
│   └── Workers/
│       └── UploadAnalysisWorkerTests.cs     # 单元测试
└── docs/modules/VlImageAnalysis/UploadAnalysisWorker/  # 本文档所在目录
    ├── 01-FEATURE.md
    ├── 02-SPEC.md
    ├── 03-DESIGN.md
    ├── 04-TASKS.md
    ├── 05-TESTS.md
    └── 06-CONVENTIONS.md
```

## 关键接口签名和数据结构定义

### Worker 类签名

```csharp
// src/Host/Services/VlImageAnalysis/UploadAnalysisWorker.cs
public class UploadAnalysisWorker : BackgroundService
{
    public UploadAnalysisWorker(
        IServiceProvider serviceProvider,
        IUploadAnalysisQueue queue,
        ILogger<UploadAnalysisWorker> logger,
        IOptions<VlAnalyzerOptions> vlOptions);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken);

    private async Task RecoverPendingRecordsAsync(CancellationToken cancellationToken);
    private async Task ProcessRecordAsync(Guid recordId, CancellationToken cancellationToken);
    private async Task MarkUnderReviewAsync(Guid recordId, IImageUploadRecordRepository repo, IUnitOfWork uow);
    private async Task MarkFailedAsync(Guid recordId, IImageUploadRecordRepository repo, IUnitOfWork uow);
}
```

### 队列接口

```csharp
// src/Domain/Services/UploadAnalysisQueue.cs
public interface IUploadAnalysisQueue
{
    bool Enqueue(Guid recordId);
    ValueTask<Guid> DequeueAsync(CancellationToken cancellationToken);
}

public class UploadAnalysisQueue : IUploadAnalysisQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions
    {
        SingleReader = true,
        SingleWriter = false
    });

    public bool Enqueue(Guid recordId) => _channel.Writer.TryWrite(recordId);
    public async ValueTask<Guid> DequeueAsync(CancellationToken cancellationToken) =>
        await _channel.Reader.ReadAsync(cancellationToken).ConfigureAwait(false);
}
```

### 依赖注入注册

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

### 注入的外部依赖

```csharp
// 构造函数签名
public UploadAnalysisWorker(
    IServiceProvider serviceProvider,
    IUploadAnalysisQueue queue,
    ILogger<UploadAnalysisWorker> logger,
    IOptions<VlAnalyzerOptions> vlOptions)
```

- `IServiceProvider`：创建 Scoped 生命周期服务（Repository、UnitOfWork、Analyzer、MistakeSubmitter）
- `IUploadAnalysisQueue`：内存队列，消费记录 ID
- `ILogger<UploadAnalysisWorker>`：日志记录
- `IOptions<VlAnalyzerOptions>`：判断 VL 是否配置

## 数据流描述（步骤序列）

### 启动恢复流程 (`RecoverPendingRecordsAsync`)

1. 创建 Scoped 服务提供者。
2. 查询所有 Processing 状态记录（最多 100 条），逐条重置为 Pending 并保存。
3. 遇到 `DbUpdateConcurrencyException` 时跳过（说明已被其他实例处理）。
4. 查询所有 Pending 状态记录（最多 1000 条），逐条入队。
5. 异常时记录 Error 日志但不中断启动。

### 单条记录处理流程 (`ProcessRecordAsync`)

1. 创建 Scoped 服务提供者，获取 Repository、UnitOfWork、Analyzer。
2. 查询记录，不存在则跳过。
3. 检查状态是否为 Pending，非 Pending 则跳过。
4. 检查图片路径是否为空，为空则直接标记 UnderReview。
5. 标记状态为 Processing 并保存，遇到并发冲突则跳过。
6. 若 VL 未配置（`IsConfigured=false`），标记为 UnderReview。
7. 若 VL 已配置，调用 `IUploadAnalyzer.AnalyzeAsync`：
   - `Skipped=true` → 标记为 UnderReview。
   - `HasGroups=true` → 逐组调用 `IMistakeSubmitter.SubmitMistakeUploadAsync`，提交失败记录 Error 日志但不影响。
   - `HasGroups=false` → 标记为 UnderReview（无分组，等待管理员手动处理）。
8. 标记为 UnderReview。
9. 分析过程异常 → 标记为 Failed。
10. 外层 try/catch 捕获所有异常，记录 "[Worker] UNCAUGHT" 日志。

### 状态流转

```
Pending ──Worker消费──▶ Processing ──成功──▶ UnderReview
                           │
                           │ 失败
                           ▼
                         Failed
```

## 错误处理策略

- **记录不存在**：跳过，记录 Warning 日志。
- **状态非 Pending**：跳过，记录 Debug 日志。
- **乐观并发冲突**：标记 Processing 时遇到 `DbUpdateConcurrencyException` → 跳过该记录；标记 UnderReview/Failed 时遇到 → 最多重试 3 次。
- **VL 分析异常**：标记为 Failed，记录 Error 日志。
- **MarkFailedAsync 重试耗尽**：`MarkFailedAsync` 在 3 次重试均失败后，记录 Warning 日志。
- **Mistake 提交异常**：记录 Error 日志，继续处理下一个分组，最终仍标记为 UnderReview。
- **外层异常**：`ProcessRecordAsync` 外层 try/catch 捕获，记录 "[Worker] UNCAUGHT" 日志，不影响后续记录。
- **启动恢复异常**：记录 Error 日志但不中断 Worker 启动。

## 依赖的外部模块接口

| 接口 | 提供能力 | 所在模块 |
| --- | --- | --- |
| `IUploadAnalysisQueue` | `Enqueue(Guid)` / `DequeueAsync(ct)` | `Ruoyu.Study.Student.Domain.Services` |
| `IUploadAnalyzer` | `AnalyzeAsync(studentId, imagePaths)` | `Ruoyu.Study.Student.Domain.Services` |
| `IMistakeSubmitter` | `SubmitMistakeUploadAsync(...)` | `Ruoyu.Study.Student.Host.Services.VlImageAnalysis` |
| `IImageUploadRecordRepository` | 记录 CRUD、状态查询 | `Ruoyu.Study.Student.Domain.Repositories` |
| `IUnitOfWork` | 事务提交 `SaveChangesAsync` | `Ruoyu.Study.Student.Domain` |
| `IOptions<VlAnalyzerOptions>` | VL 配置与开关 | `Microsoft.Extensions.Options` |
| `ILogger<UploadAnalysisWorker>` | 日志 | `Microsoft.Extensions.Logging` |

## 可测试性设计

- **依赖注入接口化**：所有外部依赖通过构造函数注入，可被 Moq 替换。
- **Scoped 服务**：`IServiceProvider` 用于创建 Scoped 生命周期服务，测试时可构建真实 `ServiceCollection`。
- **队列可替换**：`IUploadAnalysisQueue` 可用测试实现替换，手动入队触发处理。
- **配置开关**：`VlAnalyzerOptions.IsConfigured` 控制是否调用分析器，测试时可关闭。
- **失败路径可触发**：Moq 的 `ThrowsAsync` 可模拟分析器异常、Mistake 提交异常等场景。
