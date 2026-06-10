# VL 图片分析器 (VlAnalyzer)

## 功能名称和一句话概括

VL 图片分析器 — 调用外部 VL（视觉-语言）大模型 API 分析学生上传的错题图片，识别学科、年级并将图片按"同一道错题"分组，支持图片压缩、响应解析与重试机制。

## 核心用户故事

1. **系统自动识别错题属性**：作为学生上传系统，我希望在图片上传后自动调用 VL 模型识别每道错题的学科和年级，并将多张图片按题目分组，让后续错题创建流程无需人工干预。

2. **管理员调试分析结果**：作为管理员，我希望在不影响记录状态的前提下手动触发分析并查看原始响应、提示词和压缩图片，以便排查 VL 模型识别质量问题。

## 关键验收条件摘要

- AC-1：调用 `AnalyzeAsync` 时，若 `imagePaths` 为空或 null，返回 `Skipped=true`，`Groups` 为空列表。
- AC-2：图片从 OSS 下载后压缩到长边 768px（保持宽高比），以 JPEG 格式 Base64 编码发送给 VL API。
- AC-3：VL API 请求失败时自动重试（最多 `MaxRetries` 次），4xx 客户端错误（除 429）立即抛出异常不重试。
- AC-4：响应解析通过 `TryParseGroups` 提取 JSON 数组，对索引去重、范围校验（0-based, < totalImageCount），学科 1-9、年级 1-12 范围外回退默认值。
- AC-5：当 `VlAnalyzerOptions.IsConfigured=false`（ApiKey 为空）时，使用 `PlaceholderUploadAnalyzer`，返回 `Skipped=true`。

## 明确列出"范围外"（不做什么）

- 不处理上传记录的状态流转（由 UploadAnalysisWorker 负责）。
- 不提交错题到 Mistake 服务（由 IMistakeSubmitter 负责）。
- 不实现用户认证与权限校验（由上层 gRPC/API 层负责）。
- 不实现 OSS 存储桶配置变更与生命周期管理。
- 不实现前端 UI 组件与交互细节。
- 不实现审计日志、操作历史回放等非本功能所需能力。

## 文档索引

- [02-SPEC.md](./02-SPEC.md) — 详细需求与验收标准清单
- [03-DESIGN.md](./03-DESIGN.md) — 架构设计、接口签名与数据流
- [04-TASKS.md](./04-TASKS.md) — 开发/验证任务列表
- [05-TESTS.md](./05-TESTS.md) — 单元测试与集成测试计划
- [06-CONVENTIONS.md](./06-CONVENTIONS.md) — 命名约定、日志安全与代码风格
