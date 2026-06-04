# VL 图片自动分析功能 - 技术规格文档

## 1. 功能概述

VL (Vision-Language) 图片分析功能用于自动识别学生上传图片中的错题内容，包括：
- 识别图片中的学科（1-9）
- 识别图片中的年级（1-12）
- 将多张图片按"同一道错题"进行分组

该功能是上传记录自动处理流程的核心组件，通过调用外部 VL 大模型 API 实现智能分析。

## 2. 核心组件

### 2.1 VlUploadAnalyzer

**类型**：`IUploadAnalyzer` 实现类

**职责**：
- 从 OSS 下载图片并转换为 Base64 格式
- 构建 VL 模型请求（包含提示词和图片数据）
- 调用外部 VL API 进行分析
- 解析 API 响应并提取结构化结果

**文件路径**：`src/Host/Services/VlUploadAnalyzer.cs`

### 2.2 UploadAnalysisWorker

**类型**：`BackgroundService`

**职责**：
- 轮询待处理的上传记录
- 调用 `VlUploadAnalyzer` 进行分析
- 根据分析结果创建错题记录
- 更新上传记录状态

**文件路径**：`src/Host/Services/UploadAnalysisWorker.cs`

### 2.3 VlAnalyzerOptions

**类型**：配置类

**职责**：管理 VL 分析器的配置参数

**文件路径**：`src/Domain/Services/VlAnalyzerOptions.cs`

### 2.4 IUploadAnalyzer

**类型**：接口

**职责**：定义上传分析器的标准接口，支持不同实现的替换

**文件路径**：`src/Domain/Services/IUploadAnalyzer.cs`

## 3. 工作流程

```
上传记录创建 → UploadAnalysisWorker 发现 → VlUploadAnalyzer.AnalyzeAsync()
                                                ↓
                           1. 从 OSS 下载图片 → Base64 编码
                           2. 构建提示词和请求体
                           3. 调用 VL API（带重试）
                           4. 解析 JSON 响应
                           5. 验证并返回 AnalysisResult
                                                ↓
                           UploadAnalysisWorker → 创建错题记录
                                                ↓
                           更新上传记录状态为 Completed/Failed
```

## 4. 配置参数

| 参数名 | 类型 | 默认值 | 说明 |
|--------|------|--------|------|
| `ApiKey` | string | 空 | VL API 的认证密钥 |
| `ApiBaseUrl` | string | `https://api.siliconflow.cn/v1` | API 基础地址 |
| `Model` | string | `Qwen/Qwen3-VL-30B-A3B-Instruct` | 使用的 VL 模型名称 |
| `MaxTokens` | int | 1024 | API 响应最大 token 数 |
| `Temperature` | double | 0.1 | 温度参数，越低越确定性 |
| `MaxImagesPerRequest` | int | 5 | 单次请求最大图片数量 |
| `RequestTimeoutSeconds` | int | 60 | 请求超时时间（秒） |
| `MaxRetries` | int | 2 | 最大重试次数 |
| `RetryDelayMs` | int | 1000 | 重试间隔（毫秒） |

**配置示例**（appsettings.json）：
```json
{
  "VlAnalyzer": {
    "ApiKey": "your-api-key",
    "ApiBaseUrl": "https://api.siliconflow.cn/v1",
    "Model": "Qwen/Qwen3-VL-30B-A3B-Instruct",
    "MaxImagesPerRequest": 5,
    "RequestTimeoutSeconds": 60
  }
}
```

## 5. 数据模型

### 5.1 AnalysisResult（分析结果）

| 字段 | 类型 | 说明 |
|------|------|------|
| `Groups` | `List<ImageGroup>` | 分组结果列表 |
| `Skipped` | bool | 是否跳过（无图片或加载失败） |
| `RawResponse` | string | API 原始响应内容（用于调试） |

### 5.2 ImageGroup（图片分组）

| 字段 | 类型 | 说明 |
|------|------|------|
| `ImageIndices` | `List<int>` | 该组包含的图片索引（0-based） |
| `Subject` | int | 学科编号（1-9） |
| `Grade` | int | 年级编号（1-12） |
| `Description` | string | 错题描述（≤50字） |

### 5.3 学科与年级映射

**学科编号**：
| 编号 | 名称 |
|------|------|
| 1 | 语文 |
| 2 | 数学 |
| 3 | 英语 |
| 4 | 物理 |
| 5 | 化学 |
| 6 | 生物 |
| 7 | 历史 |
| 8 | 地理 |
| 9 | 政治 |

**年级编号**：
| 编号 | 名称 |
|------|------|
| 1-6 | 小学 1-6 年级 |
| 7-9 | 初中 1-3 年级 |
| 10-12 | 高中 1-3 年级 |

## 6. API 调用规范

### 6.1 请求格式

调用 `/chat/completions` 端点，请求体结构：

```json
{
  "model": "Qwen/Qwen3-VL-30B-A3B-Instruct",
  "messages": [
    {
      "role": "user",
      "content": [
        {
          "type": "text",
          "text": "【任务说明】..."
        },
        {
          "type": "image_url",
          "image_url": {
            "url": "data:image/jpeg;base64,/9j/4AAQSkZJRg..."
          }
        }
      ]
    }
  ],
  "max_tokens": 1024,
  "temperature": 0.1,
  "stream": false
}
```

### 6.2 提示词结构

提示词包含以下部分：
1. **任务说明**：分析学生上传的图片，按错题分组
2. **拆分原则**：同题同组、不同学科/题目不同组、覆盖全部图片
3. **可选学科列表**：1-9 的编号和名称映射
4. **可选年级列表**：1-12 的编号和名称映射
5. **输出要求**：必须返回合法 JSON 数组
6. **字段规则**：imageIndices、subject、grade、description 的详细说明

### 6.3 响应格式

```json
[
  {"imageIndices": [0, 1], "subject": 1, "grade": 7, "description": "语文现代文阅读"},
  {"imageIndices": [2], "subject": 3, "grade": 7, "description": "英语完形填空"}
]
```

### 6.4 响应验证规则

1. **imageIndices 验证**：
   - 索引必须在有效范围 [0, totalImageCount)
   - 索引不能重复（不同组之间）
   - 所有索引的并集必须覆盖 [0, totalImageCount)

2. **subject 验证**：
   - 必须为 1-9 的整数
   - 非法值默认修正为 1（语文）

3. **grade 验证**：
   - 必须为 1-12 的整数
   - 非法值默认修正为 7（初一）

## 7. 错误处理

### 7.1 重试机制

| 重试条件 | 处理方式 |
|----------|----------|
| HTTP 5xx 错误 | 自动重试（最多 MaxRetries 次） |
| 请求超时 | 自动重试 |
| 429 TooManyRequests | 自动重试 |
| 其他 4xx 错误 | 立即抛出异常，不重试 |

### 7.2 降级策略

| 失败场景 | 降级行为 |
|----------|----------|
| 图片加载失败 | 返回空结果，标记 Skipped=true |
| API 调用失败 | 返回空结果，标记 Skipped=false |
| 响应解析失败 | 返回空结果，标记 Skipped=false |
| 无有效分组 | 返回空 Groups 列表 |

### 7.3 日志记录

| 日志级别 | 记录内容 |
|----------|----------|
| Error | 分析失败的完整异常信息 |
| Warning | 图片加载失败、API 响应为空、JSON 解析失败 |
| Information | 重试尝试、分析完成 |
| Debug | API 原始响应内容 |

## 8. 集成方式

### 8.1 服务注册

在 `Program.cs` 中注册：

```csharp
// 注册配置
services.Configure<VlAnalyzerOptions>(configuration.GetSection("VlAnalyzer"));

// 注册分析器
services.AddHttpClient("VlAnalyzer");
services.AddTransient<IUploadAnalyzer, VlUploadAnalyzer>();

// 注册后台工作者
services.AddHostedService<UploadAnalysisWorker>();
```

### 8.2 调用方式

```csharp
// 在 Worker 中调用
var result = await _analyzer.AnalyzeAsync(studentId, imagePaths);

if (result.Skipped)
{
    // 跳过处理（无图片）
}
else if (result.Groups.Count == 0)
{
    // 分析失败，需要手动指派
}
else
{
    // 根据分组创建错题
    foreach (var group in result.Groups)
    {
        // 创建错题记录
    }
}
```

## 9. 安全考虑

### 9.1 API 密钥保护

- 密钥存储在配置文件中，不硬编码
- 生产环境使用环境变量或密钥管理服务
- 日志中禁止记录密钥信息

### 9.2 请求限制

- 限制单次请求最大图片数量（MaxImagesPerRequest）
- 设置请求超时时间，防止资源耗尽
- API 响应大小限制（MaxTokens）

### 9.3 输入验证

- 图片路径安全检查（防止路径遍历攻击）
- 响应内容严格 JSON 解析
- 输出数据范围验证（学科 1-9，年级 1-12）

## 10. 性能优化

### 10.1 图片处理

- 限制单次分析的图片数量
- 使用 Base64 编码直接传输，避免额外文件操作

### 10.2 异步处理

- 后台 Worker 异步处理，不阻塞请求线程
- 支持并发处理多个上传记录

### 10.3 缓存策略

- 已分析的图片不会重复分析（通过上传记录状态判断）
- 失败记录会延迟重试

## 11. 监控与可观测性

### 11.1 指标

| 指标 | 类型 | 说明 |
|------|------|------|
| `VlAnalysisSuccessCount` | Counter | 分析成功次数 |
| `VlAnalysisFailureCount` | Counter | 分析失败次数 |
| `VlAnalysisDuration` | Histogram | 分析耗时分布 |
| `VlApiCallCount` | Counter | API 调用次数 |
| `VlApiErrorCount` | Counter | API 错误次数 |

### 11.2 日志关键字

- `VL analysis failed` - 分析失败
- `VL analysis API returned` - API 响应状态
- `Retrying VL analysis` - 重试操作
- `Failed to load image` - 图片加载失败
- `Failed to parse VL API response` - 响应解析失败

## 12. 扩展点

### 12.1 替换分析器实现

通过 `IUploadAnalyzer` 接口，可以替换为不同的实现：

```csharp
public interface IUploadAnalyzer
{
    Task<AnalysisResult> AnalyzeAsync(string studentId, List<string> imagePaths);
}
```

### 12.2 支持其他 VL 模型

修改 `BuildRequestBody` 方法支持不同模型的 API 格式：
- OpenAI 格式
- Claude 格式
- 其他自定义格式

### 12.3 自定义提示词

将提示词模板化，支持配置不同的分析策略。