# VL API 通信协议

## 1. 概述

本文档描述 VlUploadAnalyzer 与外部 VL（Vision-Language）模型 API 之间的通信协议，包括请求格式、响应格式、重试机制和日志记录规范。

## 2. 请求格式

调用 `/chat/completions` 端点，使用 POST 方法。

### 2.1 请求头

| Header | 值 | 说明 |
|--------|-----|------|
| `Authorization` | `Bearer {ApiKey}` | API 认证 |
| `Content-Type` | `application/json` | 请求体格式 |

### 2.2 请求体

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

### 2.3 图片编码

- 图片从 OSS 下载后，先压缩到长边不超过 768px（保持宽高比），再转换为 Base64 格式
- 使用 `data:image/{mime};base64,{data}` 格式内联
- 所有图片均发送给 VL 模型进行分析，不做数量限制
- 压缩目的：识别学科/年级/分组不需要高清图片，768px 足够清晰可读，同时控制视觉 token 数量（9 张图约 27K 视觉 token，在模型上下文窗口内）

### 2.4 提示词结构

提示词（text 类型 content）包含以下部分：

1. **任务说明**：分析学生上传的图片，按错题分组
2. **拆分原则**：同题同组、不同学科/题目不同组、覆盖全部图片
3. **可选学科列表**：1-9 的编号和名称映射
4. **可选年级列表**：1-12 的编号和名称映射
5. **输出要求**：必须返回合法 JSON 数组
6. **字段规则**：imageIndices、subject、grade、description 的详细说明

完整的提示词模板见 [prompt-template.md](./prompt-template.md)。

## 3. 响应格式

### 3.1 成功响应

API 返回的 `choices[0].message.content` 为 JSON 数组字符串：

```json
[
  {"imageIndices": [0, 1], "subject": 1, "grade": 7, "description": "语文现代文阅读"},
  {"imageIndices": [2], "subject": 3, "grade": 7, "description": "英语完形填空"}
]
```

### 3.2 响应验证规则

解析响应后需进行以下验证：

| 验证项 | 规则 | 非法值处理 |
|--------|------|------------|
| imageIndices | 索引必须在 [0, totalImageCount) 范围内 | 静默过滤无效索引 |
| imageIndices | 不同组之间索引不能重复 | 整组索引重复则丢弃该组 |
| imageIndices | 所有索引的并集应覆盖 [0, totalImageCount) | 不强制校验，允许部分图片未被分配 |
| subject | 必须为 1-9 的整数 | 修正为 1（语文） |
| grade | 必须为 1-12 的整数 | 修正为 7（初一） |

## 4. 重试机制

### 4.1 重试条件

| HTTP 状态码/错误 | 处理方式 |
|-------------------|----------|
| 5xx | 自动重试 |
| 429 (TooManyRequests) | 自动重试 |
| 请求超时 | 自动重试 |
| 其他 4xx | 立即抛出异常，不重试 |

### 4.2 重试参数

| 参数 | 默认值 | 说明 |
|------|--------|------|
| `MaxRetries` | 2 | 最大重试次数 |
| `RetryDelayMs` | 1000 | 重试间隔（毫秒） |

## 5. 日志记录

### 5.1 日志级别规范

| 级别 | 记录内容 | 示例场景 |
|------|----------|----------|
| Error | 分析失败的完整异常信息 | VL API 调用异常、响应解析失败 |
| Warning | 非致命异常或异常数据 | 图片加载失败、API 响应为空、JSON 解析失败 |
| Information | 正常操作和重试 | 重试尝试、分析完成 |
| Debug | 调试信息 | API 原始响应内容 |

### 5.2 关键日志关键字

| 关键字 | 级别 | 说明 |
|--------|------|------|
| `VL analysis failed` | Error | 分析整体失败（异常） |
| `VL analysis API returned` | Warning | API 返回非成功状态码 |
| `Retrying VL analysis` | Information | 重试操作 |
| `Failed to load image` | Warning | 单张图片加载失败 |
| `Failed to parse VL API response` | Warning | 响应 JSON 解析失败 |
| `No image paths provided` | Warning | 无图片路径 |
| `No image data could be loaded` | Warning | 所有图片加载失败 |
| `VL API returned empty choices` | Warning | API 返回空 choices |
| `VL API returned empty message content` | Warning | API 返回空内容 |
| `Failed to extract groups JSON` | Warning | 无法提取分组 JSON |
