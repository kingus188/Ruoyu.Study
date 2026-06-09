# VlImageAnalysis — 设计说明

## 目录位置

```text
backend/ruoyu.student/docs/Integration/VlProvider/VlImageAnalysis/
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

## 推荐实现边界

- `IUploadAnalyzer` 负责抽象分析能力
- `VlUploadAnalyzer` 负责实际的 API 调用
- `PlaceholderUploadAnalyzer` 负责 VL 未配置时的降级
- `UploadAnalysisWorker` 负责调度和结果处理

## 请求要素

- model：VL 模型名称
- messages：包含文本 prompt 和图片 base64 数据
- temperature：生成温度
- stream：false（非流式）

## 数据流

1. Worker 从队列获取待分析记录
2. VlUploadAnalyzer 从 OSS 下载图片
3. 压缩图片并转为 base64
4. 构建 prompt（包含学科和年级选项）
5. 发送 HTTP 请求到 VL Provider
6. 解析响应，提取分组 JSON
7. 过滤无效索引和重复索引
8. 返回 AnalysisResult 给 Worker

## 错误处理

- 图片下载失败：抛异常，Worker 标记记录为 Failed
- HTTP 4xx（非 429）：不重试，直接抛异常
- HTTP 5xx / 429：重试，间隔递增
- 超时：重试
- 正常取消：不重试，直接传播
- JSON 解析失败：返回空分组，记录 warning

## 边界决策

- VL Provider 是外部服务，不可控
- 分析失败应可回退到人工处理
- 不要求 VL 分析的确定性
- 图片压缩在 student 侧完成，减少传输量
