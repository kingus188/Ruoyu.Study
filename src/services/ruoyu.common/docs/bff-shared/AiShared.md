# Ai.Shared — AI 调用共享库

路径：`src/services/ruoyu.common/src/Ruoyu.Study.Ai.Shared/`

引用方：doclibrary（LLM 文档分析）、mistake（VL 图片分析）

职责：抽取两个服务中重复的 OpenAI 兼容 API 调用基础设施（HttpClient + 重试 + SSE 流式 + 脱敏），消除约 400 行重复代码。业务逻辑（Prompt、Domain Models、业务参数）保留在各自服务。

## 共享内容清单

| 共享项 | 路径 | 引用方 | 差异处理 | 消除重复 |
|--------|------|--------|---------|---------|
| `OpenAiCompatibleClient` | `OpenAiCompatibleClient.cs` | doclibrary + mistake | 同时支持 SSE 流式（doclibrary）和非流式（mistake）两种模式；通过参数控制 | ~150 行 |
| `OpenAiSseReader` | `OpenAiSseReader.cs` | doclibrary | 独立 SSE 流式读取器，含 idle timeout 控制；mistake 不使用 | ~60 行 |
| `OpenAiResponseModels` | `OpenAiResponseModels.cs` | doclibrary + mistake | 通用响应模型（StreamChunk/Choice/Message），doclibrary 用流式模型，mistake 用非流式模型 + MessageContentConverter | ~80 行 |
| `AiClientOptions` | `AiClientOptions.cs` | doclibrary + mistake | 统一配置基类（ApiKey/BaseUrl/Model/TimeoutSeconds/MaxRetries/RetryDelayMs）；各服务继承扩展业务字段 | ~30 行 |
| `SensitiveDataMasker` | `SensitiveDataMasker.cs` | doclibrary + mistake | 从 doclibrary 提到共享库；mistake 启动日志补充 ApiKey 脱敏 | ~25 行 |

## 不抽取清单

| 项 | 理由 |
|------|------|
| `LlmSegmentationService` 业务逻辑 | 与 `DocumentProfile`/`SegmentResult` 等业务模型深度耦合，Prompt 由 doclibrary 独立维护 |
| `VlUploadAnalyzer` 业务逻辑 | 与 `VlAnalysisResult`/`VlImageGroup` 等业务模型深度耦合，图片预处理（SixLabors.ImageSharp）是 mistake 独有需求 |
| `LlmSegmentationOptions` | 含 `ContextLength`/`ChunkSize`/`MaxConcurrency` 等 doclibrary 业务字段，非通用 |
| `VlAnalyzerOptions` | 含 `RetryDelayMs` 等 mistake 业务字段，与 doclibrary 重试策略不同 |
| `MinerUPrecisionClient` | MinerU 是文档解析 SaaS，非 OpenAI 兼容 LLM API，不属于 AI 共享库范畴 |
| Prompt 模板 | 各服务业务独有，硬编码在各自服务类中 |

## 项目结构

```
src/services/ruoyu.common/src/Ruoyu.Study.Ai.Shared/
├── Ruoyu.Study.Ai.Shared.csproj
├── OpenAiCompatibleClient.cs       # 统一 OpenAI 兼容 API 客户端
├── OpenAiSseReader.cs              # SSE 流式读取器
├── OpenAiResponseModels.cs         # 通用响应模型 + MessageContentConverter
├── AiClientOptions.cs              # 统一配置基类
└── SensitiveDataMasker.cs          # ApiKey 脱敏工具
```

## 依赖关系

- 引用 `Ruoyu.Study.Common`（基础常量）
- 不引用任何业务服务（避免循环依赖）
- 不依赖 SixLabors.ImageSharp（图片预处理保留在 mistake 业务层）

## OpenAiCompatibleClient 设计

```csharp
public class OpenAiCompatibleClient
{
    public OpenAiCompatibleClient(HttpClient httpClient, AiClientOptions options, ILogger logger);

    /// <summary>
    /// 非流式调用：返回完整响应字符串。用于 VL 图片分析等短响应场景。
    /// </summary>
    public Task<string> CallAsync(object requestBody, CancellationToken ct);

    /// <summary>
    /// SSE 流式调用：返回累积的 delta.content 字符串。用于 LLM 长文本生成场景。
    /// 内部使用 OpenAiSseReader 逐 token 读取，支持 idle timeout。
    /// </summary>
    public Task<string> CallStreamingAsync(object requestBody, CancellationToken ct);
}
```

### 内部统一行为

- Bearer Token 鉴权（从 options.ApiKey 读取）
- HttpClient.BaseAddress 设为 `options.BaseUrl.TrimEnd('/') + "/"`
- 重试逻辑：`MaxRetries` 次，线性退避 `RetryDelayMs * attempt` 秒
- 超时：每次 attempt 用 `CancellationTokenSource.CreateLinkedTokenSource` + `CancelAfter(TimeoutSeconds)`
- 4xx 非 429 不重试（client error）
- 日志：调用耗时、输出长度、重试次数

### SSE 流式特殊性

`CallStreamingAsync` 内部：
- HttpClient.Timeout = InfiniteTimeSpan（避免流式被 prematurely canceled）
- 使用 `HttpCompletionOption.ResponseHeadersRead` 增量读取
- 通过 `OpenAiSseReader.ReadAsync` 逐行解析 `data: {...}` 事件
- 支持 `StreamIdleTimeoutSeconds`（idle timeout，仅 doclibrary 配置）

## AiClientOptions 配置基类

```csharp
public abstract class AiClientOptions
{
    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 60;
    public int MaxRetries { get; set; } = 2;
    public int RetryDelayMs { get; set; } = 1000;
    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
}
```

各服务继承扩展：
- doclibrary `LlmSegmentationOptions : AiClientOptions` — 新增 `ContextLength`/`ChunkSize`/`MaxConcurrency`/`StreamIdleTimeoutSeconds`
- mistake `VlAnalyzerOptions : AiClientOptions` — 无新增字段（保持现状）

## 引用方改造

### doclibrary

- `Ruoyu.Study.DocLibrary.Host.csproj` 新增 `Ai.Shared` 引用
- `LlmSegmentationService` 改造：
  - 删除 `CallLlmAsync` / `ReadSseStreamAsync` 私有方法
  - 删除 `StreamChunk`/`StreamChoice`/`StreamDelta` 私有 record
  - 注入 `OpenAiCompatibleClient`（通过 `AddHttpClient<ILlmSegmentationService, LlmSegmentationService>` 间接注入）
  - `CallLlmAsync(prompt, ct)` 改为 `_client.CallStreamingAsync(requestBody, ct)`
- `LlmSegmentationOptions` 改为继承 `AiClientOptions`
- `SensitiveDataMasker` 从 doclibrary 删除（用共享库版本）
- `Program.cs` 中 `SensitiveDataMasker.MaskApiKey` 调用不变（命名空间改为 `Ruoyu.Study.Common.Ai`）

### mistake

- `Ruoyu.Study.Mistake.Host.csproj` 新增 `Ai.Shared` 引用
- `VlUploadAnalyzer` 改造：
  - 删除 `SendRequestWithRetryAsync` 私有方法
  - 删除 `VlApiResponse`/`VlChoice`/`VlMessage`/`MessageContentConverter` 私有类
  - 改用 `OpenAiCompatibleClient.CallAsync(requestBody, ct)` 非流式调用
  - `IHttpClientFactory` 改为直接注入 `OpenAiCompatibleClient`
- `VlAnalyzerOptions` 改为继承 `AiClientOptions`
- `Program.cs` 启动日志补充 ApiKey 脱敏（用共享库 `SensitiveDataMasker`）

## 风险点

1. **LlmSegmentationService 构造函数变化**：原构造 `(HttpClient, IOptions<LlmSegmentationOptions>, ILogger)`，改造后需注入 `OpenAiCompatibleClient`。UT 需适配。
2. **VlUploadAnalyzer 构造函数变化**：原构造 `(IOssService, IHttpClientFactory, IOptions<VlAnalyzerOptions>, ILogger)`，改造后 `(IOssService, OpenAiCompatibleClient, IOptions<VlAnalyzerOptions>, ILogger)`。UT 需适配。
3. **OpenAiCompatibleClient 单例 vs HttpClient 生命周期**：HttpClient 由 `AddHttpClient<T>` 工厂管理，OpenAiCompatibleClient 本身可做 Singleton（无状态）。
4. **MessageContentConverter 共享**：原 mistake 私有类，提到共享库后需确认 doclibrary 不受影响（doclibrary 流式模式不需要 MessageContentConverter）。

## UT 策略

- 共享库暂无独立 Tests 项目（与 `UT-Strategy.md` 中「共享逻辑的 UT 在 common/test 下对应 Tests 项目中保留一份」原则不一致，待补齐）
- doclibrary 现有 UT 通过 mock `HttpMessageHandler` 验证 LLM 调用，改造后 mock 方式不变
- mistake 现有 UT 通过 mock `IHttpClientFactory` 验证 VL 调用，改造后改为 mock `OpenAiCompatibleClient`
- **UT 缺口**：`OpenAiCompatibleClient`（重试/超时/SSE 流式/4xx 不重试）、`OpenAiSseReader`（流解析边界）、`SensitiveDataMasker`（ApiKey 脱敏）应通过独立 Tests 项目覆盖，建议新建 `Ruoyu.Study.Ai.Shared.Tests`

## 执行顺序

1. 创建 `Ruoyu.Study.Ai.Shared` 项目骨架 + 加入 `Ruoyu.Study.Common.slnx`
2. 实现 `OpenAiCompatibleClient` / `OpenAiSseReader` / `OpenAiResponseModels` / `AiClientOptions` / `SensitiveDataMasker`
3. doclibrary 改造：`LlmSegmentationService` 用共享客户端，`LlmSegmentationOptions` 继承基类，删除本地 `SensitiveDataMasker`
4. mistake 改造：`VlUploadAnalyzer` 用共享客户端，`VlAnalyzerOptions` 继承基类
5. common + doclibrary + mistake 构建 + UT 验证
6. 提交并 push
