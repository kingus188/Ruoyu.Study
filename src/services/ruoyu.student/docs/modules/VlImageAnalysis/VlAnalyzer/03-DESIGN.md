# VlAnalyzer — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
src/services/ruoyu.student/
├── src/
│   ├── Domain/Services/
│   │   ├── IUploadAnalyzer.cs               # 分析器接口 + AnalysisResult/ImageGroup 模型
│   │   └── VlAnalyzerOptions.cs             # 配置选项
│   └── Host/Services/VlImageAnalysis/
│       └── VlUploadAnalyzer.cs              # VL 分析器实现
└── docs/modules/VlImageAnalysis/VlAnalyzer/          # 本文档所在目录
    ├── 01-FEATURE.md
    ├── 02-SPEC.md
    ├── 03-DESIGN.md
    ├── 04-TASKS.md
    ├── 05-TESTS.md
    └── 06-CONVENTIONS.md
```

## 关键接口签名和数据结构定义

### 分析器接口与模型

```csharp
// src/Domain/Services/IUploadAnalyzer.cs
public class ImageGroup
{
    public List<int> ImageIndices { get; set; } = new();
    public int Subject { get; set; }
    public int Grade { get; set; }
    public string? Description { get; set; }
}

public class AnalysisResult
{
    public List<ImageGroup> Groups { get; set; } = new();
    public string? RawResponse { get; set; }
    public bool Skipped { get; set; }

    /// <summary>
    /// 发送给 VL 模型的提示词
    /// </summary>
    public string? Prompt { get; set; }

    /// <summary>
    /// 压缩后的图片 base64 数据 URI 列表（data:image/jpeg;base64,...）
    /// </summary>
    public List<string> CompressedImages { get; set; } = new();

    public bool HasGroups => Groups != null && Groups.Count > 0;
}

public interface IUploadAnalyzer
{
    Task<AnalysisResult> AnalyzeAsync(string studentId, List<string> imagePaths);
}
```

### 占位实现

```csharp
// src/Domain/Services/IUploadAnalyzer.cs
public class PlaceholderUploadAnalyzer : IUploadAnalyzer
{
    public Task<AnalysisResult> AnalyzeAsync(string studentId, List<string> imagePaths)
    {
        return Task.FromResult(new AnalysisResult
        {
            Groups = new List<ImageGroup>(),
            Skipped = true
        });
    }
}
```

### 配置选项

```csharp
// src/Domain/Services/VlAnalyzerOptions.cs
public class VlAnalyzerOptions
{
    public string ApiKey { get; set; } = string.Empty;
    public string ApiBaseUrl { get; set; } = "https://api.siliconflow.cn/v1";
    public string Model { get; set; } = "Qwen/Qwen3-VL-30B-A3B-Instruct";
    public double Temperature { get; set; } = 0.1;
    public int RequestTimeoutSeconds { get; set; } = 60;
    public int MaxRetries { get; set; } = 2;
    public int RetryDelayMs { get; set; } = 1000;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
}
```

### VlUploadAnalyzer 方法签名

```csharp
// src/Host/Services/VlImageAnalysis/VlUploadAnalyzer.cs
public class VlUploadAnalyzer : IUploadAnalyzer
{
    private const int MaxImageLongSide = 768;

    // 公共入口
    public async Task<AnalysisResult> AnalyzeAsync(string studentId, List<string> imagePaths);

    // 图片加载与压缩
    private async Task<List<string>> LoadImagesAsBase64Async(List<string> imagePaths);
    private static byte[] CompressImage(byte[] imageData);

    // 请求构建
    private static string BuildPrompt(int totalImageCount);
    private string BuildRequestBody(string prompt, List<string> imageDataList);

    // 请求发送（含重试）
    private async Task<string> SendRequestWithRetryAsync(string requestBody);

    // 响应解析
    private AnalysisResult ParseResponse(string responseContent, int totalImageCount);
    private List<ImageGroup>? TryParseGroups(string content, int totalImageCount);
}
```

### 注入的外部依赖

```csharp
// 构造函数签名
public VlUploadAnalyzer(
    IOssService ossService,
    IHttpClientFactory httpClientFactory,
    IOptions<VlAnalyzerOptions> options,
    ILogger<VlUploadAnalyzer> logger)
```

- `IOssService`：从 OSS 下载图片
- `IHttpClientFactory`：创建 HTTP 客户端调用 VL API
- `IOptions<VlAnalyzerOptions>`：分析器配置（API 密钥、模型、超时、重试等）
- `ILogger<VlUploadAnalyzer>`：日志记录

## 数据流描述（步骤序列）

### 典型分析流程 (`AnalyzeAsync`)

1. 检查 `imagePaths` 是否为空或 null → 若空则返回 `Skipped=true`。
2. 调用 `LoadImagesAsBase64Async` 逐张从 OSS 下载图片：
   - `_ossService.DownloadAsync(path)` 获取流。
   - 复制到 `MemoryStream`，调用 `CompressImage` 压缩到长边 768px。
   - Base64 编码并拼接为 `data:image/jpeg;base64,{base64}` 格式。
   - 任一图片下载失败 → 抛出 `InvalidOperationException`。
3. 调用 `BuildPrompt(imagePaths.Count)` 构建中文提示词（含学科/年级选项）。
4. 调用 `BuildRequestBody(prompt, imageDataList)` 构建 OpenAI 兼容格式请求体。**请求体必须包含 `max_tokens = VlAnalyzerOptions.MaxOutputTokens`（默认 4096）**，原因是当前可用的 provider（`mimo-v2.5`、`step-3.7-flash`）是推理型模型，会在响应中产生独立的 `reasoning_content` 字段消耗 token；不显式指定 `max_tokens` 会让某些 provider 的默认 reasoning 预算耗光 content 空间，导致 `content=""` + `finish_reason="length"`，被 `TryParseGroups` 拒绝 → 整个 `AnalyzeAsync` 失败，调用方走"VL skipped"兜底。详见 SPEC 中的非功能需求小节。
5. 调用 `SendRequestWithRetryAsync(requestBody)` 发送请求（含重试逻辑）：
   - 在重试循环内通过 `IHttpClientFactory.CreateClient("VlAnalyzer")` 创建客户端，设置 `Timeout = RequestTimeoutSeconds` 秒。
   - POST 到 `{ApiBaseUrl}/chat/completions`，Authorization: `Bearer {ApiKey}`。
   - 成功 → 返回响应内容字符串。
   - 4xx（非 429）→ 立即抛出异常，不重试。
   - 5xx / 429 / 网络异常 / 超时 → 重试，最多 `MaxRetries` 次。
   - `OperationCanceledException` 且内部异常非 `TimeoutException` → 直接重新抛出，不重试。
   - 重试间隔 = `RetryDelayMs * attempt`（线性退避）。
6. 调用 `ParseResponse(responseContent, imagePaths.Count)` 解析响应：
   - 反序列化为 `VlApiResponse`，提取 `choices[0].message.content`。
   - 调用 `TryParseGroups` 从文本中提取 JSON 数组。
   - 对每个分组：过滤无效索引、去重、学科/年级范围校验与回退。
7. 返回 `AnalysisResult`（含 `Groups`、`RawResponse`、`Skipped`、`Prompt`、`CompressedImages`）。

## 错误处理策略

- **图片加载失败**：抛出 `InvalidOperationException`，消息包含图片索引和 OSS 路径，整体分析失败。
- **API 4xx 客户端错误（非 429）**：立即抛出 `InvalidOperationException`，不重试。
- **API 5xx / 429 / 网络异常 / 超时**：进入重试循环，最终全部失败则抛出最后一次异常。
- **OperationCanceledException（非超时）**：`OperationCanceledException` 且内部异常非 `TimeoutException` 时直接重新抛出，不重试（通常为外部取消）。
- **响应解析失败**：返回 `Groups` 为空列表，`Skipped=false`，记录 Warning 日志（含 studentId）。
- **空 choices**：返回 `Groups` 为空列表，`Skipped=false`，记录 Warning 日志（含 studentId）。
- **JSON 提取失败**：`TryParseGroups` 返回 null，`Groups` 为空列表，记录 Warning 日志（含 studentId）。
- **所有分组被过滤**：`TryParseGroups` 解析出分组但全部被过滤后，记录 Warning 日志（含 studentId）。
- **设计原则**：分析过程要么全部成功，要么全部失败，不存在"部分图片分析成功"的中间状态。

## 依赖的外部模块接口

| 接口 | 提供能力 | 所在模块 |
| --- | --- | --- |
| `IOssService` | `DownloadAsync(path)` 下载图片 | `Ruoyu.Study.Common.Oss` |
| `IHttpClientFactory` | `CreateClient("VlAnalyzer")` 创建 HTTP 客户端 | `Microsoft.Extensions.Http` |
| `IOptions<VlAnalyzerOptions>` | 分析器配置 | `Microsoft.Extensions.Options` |
| `ILogger<VlUploadAnalyzer>` | 日志记录 | `Microsoft.Extensions.Logging` |
| `SubjectConstants` | 学科编号→显示名映射 | `Ruoyu.Study.Common.Constants` |
| `GradeConstants` | 年级编号→显示名映射 | `Ruoyu.Study.Common.Constants` |
| `SixLabors.ImageSharp` | 图片压缩与 JPEG 编码 | NuGet 包 |

## 可测试性设计

- **依赖注入接口化**：`IOssService`、`IHttpClientFactory`、`IOptions<VlAnalyzerOptions>`、`ILogger<VlUploadAnalyzer>` 全部通过构造函数注入，可被 Moq 替换。
- **纯函数**：`CompressImage`、`BuildPrompt` 为 `static`/`private static` 纯函数，易于独立验证。
- **配置开关**：`VlAnalyzerOptions.IsConfigured` 控制是否启用 VL 分析，测试时可关闭。
- **占位实现**：`PlaceholderUploadAnalyzer` 在未配置时使用，避免对外部 API 的依赖。
- **失败路径可触发**：Moq 的 `ThrowsAsync` 可模拟 OSS 下载失败、HTTP 请求失败等场景。
