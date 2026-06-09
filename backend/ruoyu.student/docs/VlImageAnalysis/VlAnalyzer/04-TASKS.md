# VlAnalyzer — 任务清单 (TASKS)

> 说明：本功能代码已实现完成，下列任务为 **代码评审与自动化验证** 任务。

```json
[
  {
    "id": "REVIEW-01",
    "depends_on": [],
    "action": "评审 IUploadAnalyzer.cs 接口与模型定义：确认 AnalysisResult（Groups, RawResponse, Skipped, HasGroups）、ImageGroup（ImageIndices, Subject, Grade, Description）字段与文档语义一致；确认 PlaceholderUploadAnalyzer 在 Skipped=true 时返回空 Groups。",
    "files": ["src/Domain/Services/IUploadAnalyzer.cs"],
    "acceptance": "代码阅读签名与注释一致；编译通过 dotnet build。",
    "notes": "HasGroups 是计算属性，Groups 为 null 或空时返回 false。"
  },
  {
    "id": "REVIEW-02",
    "depends_on": [],
    "action": "评审 VlAnalyzerOptions.cs 配置选项：确认所有字段（ApiKey, ApiBaseUrl, Model, MaxTokens, Temperature, RequestTimeoutSeconds, MaxRetries, RetryDelayMs）的默认值与文档一致；确认 IsConfigured 计算逻辑（ApiKey 非空）。",
    "files": ["src/Domain/Services/VlAnalyzerOptions.cs"],
    "acceptance": "dotnet build；默认值与 SPEC 一致。",
    "notes": "IsConfigured 是关键开关，影响 Worker 和 DI 注册。"
  },
  {
    "id": "REVIEW-03",
    "depends_on": [],
    "action": "评审 VlUploadAnalyzer.cs 核心实现：确认 AnalyzeAsync 流程（空路径检查→加载压缩→构建提示词→构建请求体→发送请求→解析响应）；确认 CompressImage 压缩到长边 768px 且 JPEG 质量 85；确认 BuildPrompt 包含学科/年级列表；确认 SendRequestWithRetryAsync 重试逻辑（4xx 非重试、5xx 重试、线性退避）；确认 TryParseGroups 索引去重与范围校验。",
    "files": ["src/Host/Services/VlImageAnalysis/VlUploadAnalyzer.cs"],
    "acceptance": "dotnet build；代码走查流程与 DESIGN 数据流一致。",
    "notes": "重点关注 TryParseGroups 的去重逻辑和学科/年级回退默认值。"
  },
  {
    "id": "TEST-01",
    "depends_on": ["REVIEW-01", "REVIEW-02", "REVIEW-03"],
    "action": "执行空路径分析测试：调用 AnalyzeAsync 传入空列表和 null，断言返回 Skipped=true 且 Groups 为空。",
    "files": ["test/Services/VlUploadAnalyzerTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~VlUploadAnalyzerTests.AnalyzeAsync_WhenNoImages_ShouldReturnSkipped",
    "notes": "PlaceholderUploadAnalyzer 也需验证。"
  },
  {
    "id": "TEST-02",
    "depends_on": ["TEST-01"],
    "action": "执行图片压缩测试：验证 CompressImage 对超过 768px 的图片压缩后最长边 ≤ 768px，对小于 768px 的图片不放大。",
    "files": ["test/Services/VlUploadAnalyzerTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~VlUploadAnalyzerTests.CompressImage",
    "notes": "使用 SixLabors.ImageSharp 生成测试图片。"
  },
  {
    "id": "TEST-03",
    "depends_on": ["TEST-01"],
    "action": "执行 API 重试测试：模拟 5xx 响应后重试成功；模拟 4xx（非 429）立即失败；模拟超时后重试。",
    "files": ["test/Services/VlUploadAnalyzerTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~VlUploadAnalyzerTests.SendRequestWithRetry",
    "notes": "使用 Mock HttpMessageHandler 或 IHttpClientFactory。"
  },
  {
    "id": "TEST-04",
    "depends_on": ["TEST-01"],
    "action": "执行响应解析测试：验证正常 JSON 解析、空 choices、无效 JSON、索引越界、学科/年级回退、重复索引跳过。",
    "files": ["test/Services/VlUploadAnalyzerTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~VlUploadAnalyzerTests.TryParseGroups",
    "notes": "TryParseGroups 是 private 方法，需通过 AnalyzeAsync 间接测试或使用 InternalsVisibleTo。"
  },
  {
    "id": "TEST-05",
    "depends_on": ["TEST-01"],
    "action": "执行 OSS 下载失败测试：模拟第 i 张图片下载抛异常，断言 AnalyzeAsync 抛出 InvalidOperationException 且消息包含图片索引。",
    "files": ["test/Services/VlUploadAnalyzerTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~VlUploadAnalyzerTests.AnalyzeAsync_WhenOssDownloadFails",
    "notes": "验证整体分析失败原则。"
  },
  {
    "id": "BUILD-01",
    "depends_on": ["TEST-01", "TEST-02", "TEST-03", "TEST-04", "TEST-05"],
    "action": "在 Release 配置下编译解决方案并运行所有 VlAnalyzer 相关测试。",
    "files": ["backend/ruoyu.student/*.sln"],
    "acceptance": "dotnet test --configuration Release --filter FullyQualifiedName~VlUploadAnalyzer",
    "notes": "必须零警告，无测试失败。"
  }
]
```
