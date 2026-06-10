# 手动触发分析 (ManualAnalyze)

## 功能名称和一句话概括

手动触发分析 — 管理员通过 gRPC API 手动触发对单条上传记录的 VL 分析，不修改记录状态、不提交错题，仅返回完整分析结果（含原始响应、分组信息、提示词和压缩图片）供调试与预览。

## 核心用户故事

1. **管理员调试分析结果**：作为管理员，我希望在不影响记录状态的前提下手动触发 VL 分析并查看原始响应和分组结果，以便排查 VL 模型识别质量问题。

2. **管理员预览分析结果**：作为管理员，我希望在提交错题前预览分析结果（含提示词和压缩图片），以便确认识别准确性后再决定是否手动提交。

## 关键验收条件摘要

- AC-1：通过 gRPC `AnalyzeUploadRecord` 接口触发分析，输入 `record_id`，返回 `AnalyzeUploadRecordResponse`。
- AC-2：不修改上传记录的状态，不提交错题到 Mistake 服务。
- AC-3：记录不存在时返回 `StatusCode.NotFound`；`record_id` 格式无效时返回 `StatusCode.InvalidArgument`。
- AC-4：记录无图片时返回 `success=true, skipped=true`。
- AC-5：VL API 调用失败时返回 `success=false, error_message=具体错误`。
- AC-6：返回结果包含 `groups`（分组列表）、`raw_response`（原始 AI 响应）、`skipped`（是否跳过）。

## 明确列出"范围外"（不做什么）

- 不修改上传记录状态（由 UploadAnalysisWorker 负责）。
- 不提交错题到 Mistake 服务（由 Worker 或管理员手动操作负责）。
- 不实现批量手动分析（当前仅支持单条记录）。
- 不实现前端 UI 组件与交互细节。
- 不实现分析结果缓存（每次调用都重新分析）。

## 文档索引

- [02-SPEC.md](./02-SPEC.md) — 详细需求与验收标准清单
- [03-DESIGN.md](./03-DESIGN.md) — 架构设计、接口签名与数据流
- [04-TASKS.md](./04-TASKS.md) — 开发/验证任务列表
- [05-TESTS.md](./05-TESTS.md) — 单元测试与集成测试计划
- [06-CONVENTIONS.md](./06-CONVENTIONS.md) — 命名约定、日志安全与代码风格
