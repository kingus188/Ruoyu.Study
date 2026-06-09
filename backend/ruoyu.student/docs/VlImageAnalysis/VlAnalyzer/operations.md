# VL 图片分析器 - 运维文档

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

## 3. 监控与可观测性

### 3.1 日志关键字

| 关键字 | 级别 | 说明 |
|--------|------|------|
| `VL analysis failed` | Error | 分析整体失败（异常） |
| `VL analysis API returned` | Warning | API 返回非成功状态码 |
| `Retrying VL analysis` | Information | 重试操作 |
| `Failed to load image` | Warning | 单张图片加载失败 |
| `Failed to parse VL API response` | Warning | 响应解析失败 |
| `VL API returned empty choices` | Warning | API 返回空 choices |
| `Failed to extract groups JSON` | Warning | 无法提取分组 JSON |

## 4. 配置

### 4.1 配置节 `VlAnalyzer`

```json
{
  "VlAnalyzer": {
    "ApiKey": "",
    "ApiBaseUrl": "https://api.siliconflow.cn/v1",
    "Model": "Qwen/Qwen3-VL-30B-A3B-Instruct",
    "MaxTokens": 1024,
    "Temperature": 0.1,
    "RequestTimeoutSeconds": 60,
    "MaxRetries": 2,
    "RetryDelayMs": 1000
  }
}
```

**关键判断**：`ApiKey` 非空时 `IsConfigured=true`，Worker 启用 VL 分析；否则使用 PlaceholderUploadAnalyzer，所有记录直接标记 Completed。

## 5. 扩展点

### 5.1 替换分析器实现

通过 `IUploadAnalyzer` 接口替换：
- 当前实现：`VlUploadAnalyzer`
- 占位实现：`PlaceholderUploadAnalyzer`

### 5.2 支持其他 VL 模型

修改 `VlUploadAnalyzer.BuildRequestBody` 方法支持不同 API 格式：
- OpenAI 兼容格式（当前）
- Claude 格式
- 其他自定义格式

### 5.3 自定义提示词

将提示词模板化，支持配置不同的分析策略。
