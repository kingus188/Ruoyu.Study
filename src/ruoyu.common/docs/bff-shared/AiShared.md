# Ai.Shared — AI 调用共享库

> **消费方变更（ADR-0012 / ADR-0031）**：doclibrary 已迁出为外部仓库 Doctheca（携带 vendored 副本 `Doctheca.Ai`），mistake 已迁出为外部仓库 Emenda。本库在仓库内的消费方现仅剩 LoginQuotes.Shared（登录页激励语候选生成：student、teacher_portal、assistant_portal）。下文所有 `doclibrary`/`mistake` 引用描述的是原历史设计；`OpenAiSseReader`/流式能力在仓库内已无消费方，是否收缩为独立清理决策。

路径：`src/ruoyu.common/backend/Ruoyu.Study.Ai.Shared/`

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
| `VlUploadAnalyzer` 业务逻辑 | 与 `VlAnalysisResult`/`VlImageGroup` 等业务模型深度耦合，VL 图片参数保留在 mistake，解码与像素变换共用 Common GuardedImageDecoder |
| `LlmSegmentationOptions` | 含 `ContextLength`/`ChunkSize`/`MaxConcurrency` 等 doclibrary 业务字段，非通用 |
| `VlAnalyzerOptions` | 含 `RetryDelayMs` 等 mistake 业务字段，与 doclibrary 重试策略不同 |
| `MinerUPrecisionClient` | MinerU 是文档解析 SaaS，非 OpenAI 兼容 LLM API，不属于 AI 共享库范畴 |
| Prompt 模板 | 各服务业务独有，硬编码在各自服务类中 |

## 项目结构

```
src/ruoyu.common/backend/Ruoyu.Study.Ai.Shared/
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
- 不直接处理图像；mistake 的 VL 参数通过 Common GuardedImageDecoder 实施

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

- **独立 Tests 项目**：`Ruoyu.Study.Ai.Shared.Tests`（xUnit + Moq + FluentAssertions），路径 `src/ruoyu.common/test/Ruoyu.Study.Ai.Shared.Tests/`
- 覆盖范围与用例数：

| 被测类 | 用例数 | 覆盖内容 |
|--------|--------|---------|
| `AiClientOptions` | 4 | IsConfigured 空值/空白/有值；默认值 |
| `SensitiveDataMasker` | 5 | null/空串/短 key(<8)/标准 key/刚好 8 字符 |
| `OpenAiResponseModels` (MessageContentConverter) | 6 | string 格式 / array+type:text / array+content / array 原始 string (join \n) / null / unknown type → null |
| `OpenAiSseReader` | 9 | constructor 默认值/自定义值；正常 SSE + [DONE]；空行 + 注释跳过；malformed JSON 跳过；空流；无 [DONE] EOF 终止。idle timeout and caller cancellation with a stalled asynchronous stream |
| `OpenAiCompatibleClient` | 8 | 构造函数 BaseAddress/Authorization/Timeout；CallAsync 成功；CallAsync 4xx 不重试；CallAsync 5xx 重试；CallStreamingAsync 无 SseReader 抛异常；CallStreamingAsync 成功；CallStreamingAsync 5xx 重试 |

**OpenAiSseReader timeout verification (.NET 10)**: EOF is detected from the null result of the awaited `ReadLineAsync`, without a synchronous `EndOfStream` probe. Tests use a stalled `Stream` whose asynchronous read observes cancellation and whose synchronous read throws; they verify idle timeout conversion to `TimeoutException` and preservation of caller cancellation. The former in-repository Mistake consumer was non-streaming (it moved out to the external Emenda repository, ADR-0031); these unit tests do not claim deployed streaming acceptance.

- doclibrary 现有 UT 通过 mock `HttpMessageHandler` 验证 LLM 调用，改造后 mock 方式不变
- mistake 现有 UT 通过 mock `IHttpClientFactory` 验证 VL 调用，改造后改为 mock `OpenAiCompatibleClient`

## UT 暴露的 bug 修复

UT 补充过程中发现以下 bug，已在补 UT 同时修复：

### BUG-AISHARED-001：MessageContentConverter 对 plain string array 抛异常

- **现象**：当 `content` 为 `["line1","line2"]` 这种纯字符串数组时，反序列化抛 `JsonException`
- **根因**：`MessageContentConverter.Read` 的前两个 `foreach` 循环直接调用 `element.TryGetProperty(...)`，对 `JsonValueKind.String` 元素会抛 `InvalidOperationException`（"element of type 'Object', but target has type 'String'"）
- **预期行为**：前两个循环（找 `type:text` / 找 `text` 属性）应跳过非 Object 元素，由第三个循环收集所有 plain string 并用 `\n` join
- **修复**：在两个 `foreach` 开头加 `if (element.ValueKind != JsonValueKind.Object) continue;`
- **覆盖 UT**：`OpenAiResponseModelsTests.MessageContent_ArrayOfPlainStrings_JoinsWithNewline`

## 执行顺序

1. 创建 `Ruoyu.Study.Ai.Shared` 项目骨架 + 加入 `Ruoyu.Study.Common.slnx`
2. 实现 `OpenAiCompatibleClient` / `OpenAiSseReader` / `OpenAiResponseModels` / `AiClientOptions` / `SensitiveDataMasker`
3. doclibrary 改造：`LlmSegmentationService` 用共享客户端，`LlmSegmentationOptions` 继承基类，删除本地 `SensitiveDataMasker`
4. mistake 改造：`VlUploadAnalyzer` 用共享客户端，`VlAnalyzerOptions` 继承基类
5. common + doclibrary + mistake 构建 + UT 验证
6. 提交并 push
