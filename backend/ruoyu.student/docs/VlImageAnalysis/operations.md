# VL 图片分析功能 - 运维指南

## 1. 安全

### 1.1 API 密钥保护

- 密钥存储在配置文件中，不硬编码到代码
- 生产环境使用环境变量或密钥管理服务
- 日志中禁止记录密钥信息

### 1.2 请求限制

- 图片发送前压缩到长边 768px，控制视觉 token 数量
- 设置请求超时时间（`RequestTimeoutSeconds`），防止长时间阻塞
- API 响应大小限制（`MaxTokens`），控制输出规模

### 1.3 输入验证

- 响应内容严格 JSON 解析，防止注入
- 输出数据范围验证：学科 1-9，年级 1-12

## 2. 性能

### 2.1 图片处理

- 图片从 OSS 下载后压缩到长边 768px（保持宽高比），再 Base64 编码传输
- 压缩后 9 张图约 27K 视觉 token，在模型上下文窗口内

### 2.2 异步处理

- 后台 Worker 异步处理，不阻塞请求线程
- 支持并发处理多个上传记录

### 2.3 缓存策略

- 已分析的图片不会重复分析（通过上传记录状态判断）
- 失败记录需管理员手动重置状态后才会重新入队

## 3. 监控与可观测性

### 3.1 指标

> **注意**：以下指标为规划中的监控项，当前尚未实现。

| 指标 | 类型 | 说明 |
|------|------|------|
| `VlAnalysisSuccessCount` | Counter | 分析成功次数 |
| `VlAnalysisFailureCount` | Counter | 分析失败次数 |
| `VlAnalysisDuration` | Histogram | 分析耗时分布 |
| `VlApiCallCount` | Counter | API 调用次数 |
| `VlApiErrorCount` | Counter | API 错误次数 |

### 3.2 日志关键字

| 关键字 | 级别 | 说明 |
|--------|------|------|
| `VL analysis failed` | Error | 分析整体失败（异常） |
| `VL analysis API returned` | Warning | API 返回非成功状态码 |
| `Retrying VL analysis` | Information | 重试操作 |
| `Failed to load image` | Warning | 单张图片加载失败 |
| `Failed to parse VL API response` | Warning | 响应解析失败 |
| `No image paths provided` | Warning | 无图片路径 |
| `No image data could be loaded` | Warning | 所有图片加载失败 |
| `VL API returned empty choices` | Warning | API 返回空 choices |
| `VL API returned empty message content` | Warning | API 返回空内容 |
| `Failed to extract groups JSON` | Warning | 无法提取分组 JSON |

## 4. 扩展点

### 4.1 替换分析器实现

通过 `IUploadAnalyzer` 接口，可以替换为不同的实现：

```csharp
public interface IUploadAnalyzer
{
    Task<AnalysisResult> AnalyzeAsync(string studentId, List<string> imagePaths);
}
```

当前实现为 `VlUploadAnalyzer`，占位实现为 `PlaceholderUploadAnalyzer`。

### 4.2 支持其他 VL 模型

修改 `VlUploadAnalyzer.BuildRequestBody` 方法可支持不同模型的 API 格式：
- OpenAI 兼容格式（当前）
- Claude 格式
- 其他自定义格式

### 4.3 自定义提示词

将提示词模板化，支持配置不同的分析策略。提示词模板见 [prompt-template.md](./prompt-template.md)。
