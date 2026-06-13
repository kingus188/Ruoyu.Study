# VlImageAnalysis — 设计说明

## 目录位置

```text
src/services/ruoyu.student/docs/Integration/VlProvider/VlImageAnalysis/
├── 01-FEATURE.md
├── 02-SPEC.md
├── 03-DESIGN.md
├── 04-TASKS.md
├── 05-TESTS.md
└── 06-CONVENTIONS.md
```

## 交互双方

- 调用方：`ruoyu.student`（VlUploadAnalyzer）
- 被调用方：VL Provider（SiliconFlow API）
- 协议：HTTP（OpenAI 兼容 chat/completions）
- 触发者：UploadAnalysisWorker

## 外部契约

- 端点：`POST {ApiBaseUrl}/chat/completions`
- 认证：`Authorization: Bearer {ApiKey}`
- 请求格式：OpenAI 兼容 chat/completions（model, messages, temperature, stream=false）
- 响应格式：`choices[0].message.content` 包含 JSON 数组

## 输入输出

### 输入

- `studentId`：学生 ID
- `imagePaths`：图片的 OSS 路径（建议不超过 9 张，为 VL 分析能力边界）

### 输出（AnalysisResult）

- `Groups`：分组列表，每组含 imageIndices、subject、grade、description
- `RawResponse`：VL Provider 原始响应
- `Skipped`：是否跳过（VL 未配置时为 true）

## 降级策略

- VL 未配置（ApiKey 为空）：上传记录在上传阶段直接标记为 UnderReview，不经过 Worker 和 IUploadAnalyzer
- Worker 处理记录时若 VL 未配置，同样直接标记为 UnderReview，不调用 IUploadAnalyzer
- PlaceholderUploadAnalyzer 仅在管理端手动分析（`AnalyzeUploadRecord` RPC）时被调用，返回 `Skipped=true`
- 分析失败：Worker 标记记录为 Failed，不破坏原始上传记录
- 分析跳过：Worker 标记记录为 UnderReview，等待管理员人工处理

## 失败语义

- VL Provider 不可用：分析失败，记录标记为 Failed
- 分析超时：同上
- 响应解析失败：返回空分组，记录 warning，不抛异常
- 部分图片索引未覆盖：记录 warning，已覆盖的分组仍有效

## 实现级细节

压缩策略、prompt 构造、HTTP 请求体细节、响应解析、重试逻辑、Placeholder 实现等内部设计见 [VlAnalyzer DESIGN](../../VlImageAnalysis/VlAnalyzer/03-DESIGN.md)。

## 边界决策

- VL Provider 是外部服务，不可控
- 分析失败应可回退到人工处理
- 不要求 VL 分析的确定性
- 图片压缩在 student 侧完成，减少传输量
